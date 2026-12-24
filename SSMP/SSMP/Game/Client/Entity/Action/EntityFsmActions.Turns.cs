using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using SSMP.Networking.Packet.Data;
using UnityEngine;

// ReSharper disable UnusedMember.Local
// ReSharper disable NotAccessedField.Local

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 sounds A, NOTES 1420) A body's turn sound and its sing, which SSMP never sent (CopiedSounds): the scene
/// host's game sends each with its table's pick, and the other games' copy plays that clip.
/// </summary>
internal static partial class EntityFsmActions {
    /// <summary>The clip table picks a turn made while it runs (null outside a turn), each with its pick.</summary>
    private static List<(RandomAudioClipTable Table, AudioClip? Clip)>? _turnPicks;

    /// <summary>The turn being told to the copies (from its UpdateAnimation) and the picks it made.</summary>
    private static (object? Action, List<(RandomAudioClipTable Table, AudioClip? Clip)>? Picks) _toldTurn;

    private static Hook? _faceV4TurnHook;
    private static Hook? _faceV5TurnHook;
    private static Hook? _faceTk2dTurnHook;
    private static Hook? _faceDirectionFlipHook;
    private static Hook? _faceV2FlipHook;

    /// <summary>The child sprite's turn being told to the copies (from its DoFace) and its new facing.</summary>
    private static (object? Action, float ScaleX) _toldFlip;

    /// <summary>
    /// (0.7.1 World, known-differences row 118) Whether a turn of a body's child sprite (FaceDirection, FaceObjectV2 on
    /// a "Sprite" child: the Giant Flea, the Hornet Dragonfly, Sherma) reaches the copies. Its clip and facing were the
    /// child's own, which no copy followed (an entity's clips and scale are its own object's), so the other screen's
    /// Giant Flea flew on unturned. Not inlined: giant_flea_turn's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TurnsChildSprites() => true;

    /// <summary>
    /// Hooks each FaceObject's turn (its private UpdateAnimation, where it plays its turn tables); from the static
    /// constructor. A hook that fails (a game update renamed it) is logged, and the copies stay silent on turns as
    /// before.
    /// </summary>
    private static void HookTurns() {
        try {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            _faceV4TurnHook = new Hook(typeof(FaceObjectV4).GetMethod("UpdateAnimation", flags)!,
                (Action<Action<FaceObjectV4>, FaceObjectV4>) ((orig, self) => Turned(() => orig(self), self)));
            _faceV5TurnHook = new Hook(typeof(FaceObjectV5).GetMethod("UpdateAnimation", flags)!,
                (Action<Action<FaceObjectV5>, FaceObjectV5>) ((orig, self) => Turned(() => orig(self), self)));
            _faceTk2dTurnHook = new Hook(typeof(FaceObjectTk2dSpriteScale).GetMethod("UpdateAnimation", flags)!,
                (Action<Action<FaceObjectTk2dSpriteScale>, FaceObjectTk2dSpriteScale>) ((orig, self) =>
                    Turned(() => orig(self), self)));
        } catch (Exception e) {
            Logging.Logger.Error($"Could not hook the FaceObject turns, copies stay silent on turns:\n{e}");
        }

        try {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            _faceDirectionFlipHook = new Hook(typeof(FaceDirection).GetMethod("DoFace", flags)!,
                (Action<Action<FaceDirection>, FaceDirection>) ((orig, self) =>
                    Flipped(() => orig(self), self, self.gameObject, self.playNewAnimation)));
            _faceV2FlipHook = new Hook(typeof(FaceObjectV2).GetMethod("DoFace", flags)!,
                (Action<Action<FaceObjectV2>, FaceObjectV2>) ((orig, self) =>
                    Flipped(() => orig(self), self, self.objectA, self.playNewAnimation)));
        } catch (Exception e) {
            Logging.Logger.Error($"Could not hook the child sprites' turns, copies stay unturned:\n{e}");
        }
    }

    /// <summary>
    /// A face action's turn in this game: when it flipped a child sprite of its body (not the body itself, whose clip and
    /// scale reach the copies already) and plays a clip on it, the action is told to its entity with the new facing.
    /// </summary>
    private static void Flipped(System.Action face, HutongGames.PlayMaker.FsmStateAction self,
        HutongGames.PlayMaker.FsmOwnerDefault sprite, bool plays) {
        var target = plays && self.Fsm != null ? self.Fsm.GetOwnerDefaultTarget(sprite) : null;
        if (target == null || target == self.Fsm!.GameObject || !TurnsChildSprites()) {
            face();
            return;
        }

        var before = target.transform.localScale.x;
        face();
        var after = target.transform.localScale.x;
        if (after == before) {
            return;
        }

        _toldFlip = (self, after);
        try {
            FsmActionHooks.Tell(self);
        } finally {
            _toldFlip = default;
        }
    }

    /// <summary>A child sprite's turn's network data: its new facing (its scale's x), only when told from the turn.</summary>
    private static bool WriteFlip(EntityNetworkData data, object action) {
        if (_toldFlip.Action != action) {
            return false;
        }

        data.Packet.Write(_toldFlip.ScaleX);
        return true;
    }

    /// <summary>A copied child sprite's turn: the copy's same child faces the sent way and plays the turn's clip from its
    /// start, as the action does.</summary>
    private static void PlayFlip(EntityNetworkData? data, HutongGames.PlayMaker.Fsm fsm,
        HutongGames.PlayMaker.FsmOwnerDefault sprite, string? clip) {
        // a start-up state's action comes with no data (EntityInitializer): no turn to play
        if (data == null) {
            return;
        }

        var scaleX = data.Packet.ReadFloat();
        var target = fsm.GetOwnerDefaultTarget(sprite);
        if (target == null) {
            return;
        }

        var scale = target.transform.localScale;
        target.transform.localScale = new Vector3(scaleX, scale.y, scale.z);
        if (string.IsNullOrEmpty(clip) || !target.TryGetComponent<tk2dSpriteAnimator>(out var animator) ||
            animator.GetClipByName(clip) == null) {
            return;
        }

        animator.Play(clip);
        animator.PlayFromFrame(0);
    }

    #region FaceDirection

    /// <summary>Builds network data from the FSM action: a child sprite's turn (Flipped).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FaceDirection action) => WriteFlip(data, action);

    /// <summary>Applies network data to the FSM action: the copy's child sprite turned, its clip played.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FaceDirection action) =>
        PlayFlip(data, action.Fsm, action.gameObject, action.newAnimationClip?.Value);

    #endregion

    #region FaceObjectV2

    /// <summary>Builds network data from the FSM action: a child sprite's turn (Flipped).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FaceObjectV2 action) => WriteFlip(data, action);

    /// <summary>Applies network data to the FSM action: the copy's child sprite turned, its clip played.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FaceObjectV2 action) =>
        PlayFlip(data, action.Fsm, action.objectA, action.newAnimationClip?.Value);

    #endregion

    /// <summary>
    /// A turn in this game: its table picks kept while it runs, then the action told to its entity (the scene host's
    /// sends it; a copy's FSM runs no turn).
    /// </summary>
    private static void Turned(System.Action turn, HutongGames.PlayMaker.FsmStateAction self) {
        var outer = _turnPicks;
        var picks = _turnPicks = [];
        try {
            turn();
        } finally {
            _turnPicks = outer;
        }

        if (!CopiedSounds.SendsTurn(picks.Count, true)) {
            return;
        }

        _toldTurn = (self, picks);
        try {
            FsmActionHooks.Tell(self);
        } finally {
            _toldTurn = default;
        }
    }

    /// <summary>
    /// A turn's network data: its tables' picks in their order (1 and the clip's name, or 0 for none), only when told
    /// from the turn; its OnEnter's own hook sends nothing.
    /// </summary>
    private static bool WriteTurn(EntityNetworkData data, object action, IReadOnlyList<RandomAudioClipTable?> tables) {
        var picks = _toldTurn.Action == action ? _toldTurn.Picks : null;
        if (!CopiedSounds.SendsTurn(picks?.Count ?? 0, picks != null)) {
            return false;
        }

        data.Packet.Write((byte) tables.Count);
        foreach (var table in tables) {
            var pick = picks!.FirstOrDefault(p => table != null && p.Table == table);
            var clip = pick.Table != null ? pick.Clip : null;
            data.Packet.Write(clip != null ? (byte) 1 : (byte) 0);
            if (clip != null) {
                data.Packet.Write(clip.name);
            }
        }

        return true;
    }

    /// <summary>A copied turn: each table plays the scene host's pick (none where it played none) at the body.</summary>
    private static void PlayTurn(EntityNetworkData? data, HutongGames.PlayMaker.FsmOwnerDefault objectA,
        HutongGames.PlayMaker.Fsm fsm, IReadOnlyList<RandomAudioClipTable?> tables) {
        // a start-up state's action comes with no data (EntityInitializer): no turn to play
        if (data == null) {
            return;
        }

        var body = fsm.GetOwnerDefaultTarget(objectA);
        var count = data.Packet.ReadByte();
        for (var i = 0; i < count; i++) {
            var table = i < tables.Count ? tables[i] : null;
            PlayWithPick(data, table, () => {
                if (table != null && body != null) {
                    table.SpawnAndPlayOneShot(body.transform.position);
                }
            });
        }
    }

    #region FaceObjectV4

    /// <summary>Builds network data from the FSM action: a turn's pick of its turn table.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FaceObjectV4 action) =>
        WriteTurn(data, action, [action.turnAudioClipTable]);

    /// <summary>Applies network data to the FSM action: the turn's sound, the copy not turned (its scale is followed).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FaceObjectV4 action) =>
        PlayTurn(data, action.ObjectA, action.Fsm, [action.turnAudioClipTable]);

    #endregion

    #region FaceObjectV5

    /// <summary>Builds network data from the FSM action: a turn's picks of its turn tables.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FaceObjectV5 action) =>
        WriteTurn(data, action, action.turnAudioClipTables ?? []);

    /// <summary>Applies network data to the FSM action: the turn's sounds, the copy not turned.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FaceObjectV5 action) =>
        PlayTurn(data, action.ObjectA, action.Fsm, action.turnAudioClipTables ?? []);

    #endregion

    #region FaceObjectTk2dSpriteScale

    /// <summary>Builds network data from the FSM action: a turn's pick of its turn table.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FaceObjectTk2dSpriteScale action) =>
        WriteTurn(data, action, [action.turnAudioClipTable]);

    /// <summary>Applies network data to the FSM action: the turn's sound, the copy not turned.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FaceObjectTk2dSpriteScale action) =>
        PlayTurn(data, action.ObjectA, action.Fsm, [action.turnAudioClipTable]);

    #endregion

    /// <summary>
    /// A sing's network data: 1 and its table's pick of this frame (WritePick), or 0 for a sing with no table, which
    /// plays its source's own clip (the Skull King's Audio Loop Sing); then the start time the scene host's source plays
    /// from. Nothing when the sing played nothing (a visibly threaded body's EnemySingControl).
    /// </summary>
    private static bool WriteSing(EntityNetworkData data, RandomAudioClipTable? table, AudioSource? source) {
        if (!CopiedSounds.CopiesTurnsAndSings() || source == null) {
            return false;
        }

        if (table == null) {
            if (!source.isPlaying) {
                return false;
            }

            data.Packet.Write((byte) 0);
        } else {
            if (_lastPick.Table != table || _lastPick.Frame != Time.frameCount) {
                return false;
            }

            data.Packet.Write((byte) 1);
            WritePick(data, table);
        }

        data.Packet.Write(source.time);
        return true;
    }

    /// <summary>
    /// A copied sing: the scene host's clip from the table, played on the copy's source from the host's start time,
    /// and stopped when the copy leaves the state (as the game's OnExit does, unless the action keeps it).
    /// </summary>
    private static void PlaySing(EntityNetworkData? data, HutongGames.PlayMaker.Fsm fsm, string stateName,
        RandomAudioClipTable? table, AudioSource? source, bool stopsOnExit) {
        // a start-up state's action comes with no data (EntityInitializer): no sing to play
        if (data == null || source == null) {
            return;
        }

        var fromTable = data.Packet.ReadByte() == 1;
        var clip = source.clip;
        if (fromTable) {
            PlayWithPick(data, table, () => clip = table != null ? table.SelectClip(forcePlay: true) : null);
        }

        var hostTime = data.Packet.ReadFloat();
        if (fromTable && table != null) {
            source.clip = clip;
            source.pitch = table.SelectPitch();
            source.volume = table.SelectVolume();
        }

        source.Stop();
        if (clip != null) {
            source.time = CopiedSounds.SingStart(hostTime < 0f ? null : hostTime, clip.length);
        }

        source.Play();
        if (!stopsOnExit) {
            return;
        }

        new ActionInState {
            Fsm = fsm,
            StateName = stateName,
            ExitAction = () => {
                if (source != null) source.Stop();
            }
        }.Register();
    }

    #region EnemySingControl

    /// <summary>Builds network data from the FSM action: its sing's pick and start time.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, EnemySingControl action) =>
        WriteSing(data, action.singAudioTable.Value as RandomAudioClipTable,
            action.audioPlayer.Value != null ? action.audioPlayer.Value.GetComponent<AudioSource>() : null);

    /// <summary>
    /// Applies network data to the FSM action: the sing's sound and (coop, 0.7 looks) its thread effect
    /// (<see cref="ShowSingThreads"/>). Its needolin text, timer and cooldown stay the scene host's game's (the copy's
    /// state follows the host's).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, EnemySingControl action) {
        PlaySing(data, action.Fsm, action.State.Name, action.singAudioTable.Value as RandomAudioClipTable,
            action.audioPlayer.Value != null ? action.audioPlayer.Value.GetComponent<AudioSource>() : null,
            !action.dontStopAudioOnExit.Value);
        // a start-up state's action comes with no data: no sing, so no threads
        if (data != null) ShowSingThreads(action);
    }

    /// <summary>EnemySingControl's own sizing of the threads to the singer's collider.</summary>
    private static readonly MethodInfo MatchSingEffects =
        typeof(EnemySingControl).GetMethod("MatchEffectsToObject", BindingFlags.Static | BindingFlags.NonPublic)!;

    /// <summary>
    /// (coop, 0.7 looks, C10 step 2b) The sing's thread effect on the copy, as EnemySingControl's OnEnter, OnUpdate and
    /// OnExit do it (SingThreads): spawned at the copy's effect origin (or the action's spawn point) and sized to its
    /// collider, kept there each frame, and when the copy's state leaves, recycled with SilkPossesionObjSingEnd left on
    /// the body. Lace's, the Moss Mothers' and the Skull King's sings come through here.
    /// </summary>
    private static void ShowSingThreads(EnemySingControl action) {
        var body = action.Fsm.GetOwnerDefaultTarget(action.enemyGameObject);
        if (body == null) return;
        var black = body.GetComponent<BlackThreadState>();
        if (!SingThreads.Shows(action.noThreadEffects.Value, black != null && black.IsInForcedSing)) return;

        var hit = body.GetComponent<EnemyHitEffectsRegular>();
        var offset = hit != null ? (Vector2) hit.EffectOrigin : Vector2.zero;
        var alt = action.altThreadSpawnPoint.Value;
        var prefab = SingThreads.Puppet(action.noPuppetString.Value, global::GameManager.instance.playerData.blackThreadWorld)
            ? global::GlobalSettings.Effects.SilkPossesionObjSing
            : global::GlobalSettings.Effects.SilkPossesionObjSingNoPuppet;
        if (prefab == null) return;
        var threads = prefab.Spawn(alt != null ? alt.transform.position : body.transform.TransformPoint(offset));
        var args = new object[] { body, threads, Vector2.zero };
        MatchSingEffects.Invoke(null, args);
        offset = (Vector2) args[2];

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = SSMP.Util.MonoBehaviourUtil.Instance.StartCoroutine(Follow()),
            ExitAction = () => {
                if (threads != null) threads.Recycle();
                var end = global::GlobalSettings.Effects.SilkPossesionObjSingEnd;
                if (body == null || end == null) return;
                end.Spawn(body.transform.position).transform.parent = body.transform;
            }
        }.Register();
        return;

        System.Collections.IEnumerator Follow() {
            while (threads != null && body != null) {
                threads.transform.position = alt != null ? alt.transform.position : body.transform.TransformPoint(offset);
                yield return null;
            }
        }
    }

    #endregion

    #region PlayEnemySingAudio

    /// <summary>The source a PlayEnemySingAudio plays on: its target's own.</summary>
    private static AudioSource? SingSource(PlayEnemySingAudio action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return target != null ? target.GetComponent<AudioSource>() : null;
    }

    /// <summary>Builds network data from the FSM action: its sing's pick and start time.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayEnemySingAudio action) =>
        WriteSing(data, action.singAudioTable, SingSource(action));

    /// <summary>Applies network data to the FSM action: the sing, stopped when the copy leaves the state.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayEnemySingAudio action) =>
        PlaySing(data, action.Fsm, action.State.Name, action.singAudioTable, SingSource(action), true);

    #endregion
}
