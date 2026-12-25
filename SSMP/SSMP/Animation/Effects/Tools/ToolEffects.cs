using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Fsm;
using SSMP.Internals;
using SSMP.Util;
using TeamCherry.NestedFadeGroup;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.1) The effects of another player's tools of the hero's tool FSM, beside the pose (ToolPose) and the shots
/// (ToolShot): the Drill's flash, burst and impact, the Silkshots' spit, flash and smoke, the Phials' glow, flash and
/// spatter, the Rosary Cannon's shoot effect, and what those states spawn (Flintslate's effect with its sounds, the
/// Drill's rock hit, the empty syringe), and the cartridge or casing they fling. Each state of those tools that shows one is sent as its index when it starts,
/// with Flintslate's element; the other games run that state's effect actions from their own copy of the same FSM on
/// copies at that player, which hurt nothing (RemoteToolCopy).
/// </summary>
internal class ToolEffects : BaseAttackTool {
    private const string Hook = "SSMP tool effects";

    /// <summary>Shown elsewhere (ToolPose, SnipeShot), or hurting (the Drill's damager).</summary>
    private static readonly string[] Elsewhere =
        ["Tool Hornet", "Gun Sprite", "SnipeShot Impact", "SnipeShot Trail", "Screw Attack Damager"];

    /// <summary>The Drill's poison overlay and particles, shown with the Pollip Pouch on (part 4).</summary>
    private static readonly string[] Poison =
        ["Tool Hornet Poison Screw Attack", "Pt ScrewAttack Poison Trail", "Pt ScrewAttack Poison Impact"];

    /// <summary>What ToolShot fires already.</summary>
    private static readonly string[] Shots = ["WebShot Bullet", "WebShot Bullet A", "Tool Lightning Rod", "Geo Small Projectile"];

    private const string FlintState = "Set Fire Flint";
    private const string FlintObject = "Flint Effects Object";

    private static readonly Dictionary<GameObject, Dictionary<GameObject, GameObject>> Copies = new();
    private static readonly Dictionary<GameObject, List<ParticleSystem>> InState = new();
    private static readonly Dictionary<GameObject, FlintUseEffects> Flints = new();
    private static readonly Dictionary<GameObject, Dictionary<string, GameObject?>> Picks = new();

    /// <summary>
    /// Each player's copies of what their states spawned, by the variable the state stored it in (the Snare Setter's
    /// trap, "Spawned"; its loop effect, "Loop Effect"; its dive effect, "Snare Dive Effect"), for the later actions on it.
    /// </summary>
    private static readonly Dictionary<GameObject, Dictionary<string, GameObject>> Spawned = new();

    /// <summary>The twin's switch (pose_tools+effects): false sends no tool effect.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Sends() => true;

    /// <summary>
    /// The twin's switch (pose_tools+picks): false reads the picks as the state starts, before its own pouch check set
    /// their test (the Plasmium Phial's poison glow sent as the plain one).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PicksAtEnd() => true;

    /// <summary>
    /// The twin's switch (pose_tools+snare): false sends none of the Snare Setter's trap's place, snap or end, so the
    /// other games' copy lies where their copy of the player stood and never snaps.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SnaresAsSent() => true;

    /// <summary>A trap event's kinds (<see cref="SnareEvent"/>), sent as state index <see cref="SnareIndex"/>.</summary>
    public const byte SnareBlast = 1, SnareEnd = 2, Settled = 3, Imbued = 4;
    private const int SnareIndex = 0xffff;
    private static Action<byte[]>? _send;

    /// <summary>
    /// Each player's copies of their Snare Setter traps here, newest last: they snap and go as that player's game's
    /// traps did (SilkSnare, GamePatcher), never on this game's own enemies.
    /// </summary>
    private static readonly Dictionary<GameObject, List<SilkSnare>> Snares = new();

    private static readonly AccessTools.FieldRef<SilkSnare, Coroutine?> SnareEnding =
        AccessTools.FieldRefAccess<SilkSnare, Coroutine?>("endRoutine");

    /// <summary>This game's own trap snapped (Blast) or began to go (End): sent with where it lies.</summary>
    public static void SnareEvent(SilkSnare snare, byte kind) {
        if (_send == null || !Sends() || !SnaresAsSent()) return;
        var at = snare.transform.position;
        _send([0xff, 0xff, kind, ..BitConverter.GetBytes(at.x), ..BitConverter.GetBytes(at.y)]);
    }

    /// <summary>
    /// The twin's switch (pose_tools+imbue): false sends no needle coating, so the other games show none of the fire
    /// Flintslate leaves on the needle (its flashing, light and ember particles with their loop).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ImbuesAsSent() => true;

    /// <summary>
    /// The twin's switch (pose_tools+entry): false sends no lit needle again when a player comes in, so the one who came
    /// in (or the room they came into) shows no fire on that player's copy.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsOnEntry() => true;

    /// <summary>
    /// The twin's switch (pose_tools+ends): false sends no end of the coating, so the other games keep the fire on
    /// that player's copy until the time it was sent with runs out.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsEnd() => true;

    /// <summary>
    /// The twin's switch (needle_element+place): false leaves another player's flames following this game's own hero.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CoatsTheCopy() => true;

    private static NailElements _imbued;
    private static HeroNailImbuement? _imbuement;

    /// <summary>A player's needle coating here: its flashing, its light's copy, its particles' copy, and which use.</summary>
    private class Coating {
        public SpriteFlash.FlashHandle Flash;
        public NestedFadeGroupBase? Light;
        public PlayParticleEffects? Particles;
        public NailElements Element;
        public int Use;
    }

    private static readonly Dictionary<GameObject, Coating> Coatings = new();

    /// <summary>
    /// This game's needle coating set (HeroNailImbuement.SetElement, GamePatcher): sent when it changed, or was lit
    /// again (Flintslate used again starts its time anew).
    /// </summary>
    public static void ImbuementSet(HeroNailImbuement self) {
        if (!HeroController.instance || self != HeroController.instance.NailImbuement) return;
        var element = self.GetCurrentElement(includeNailArt: true);
        if (element == _imbued && element == NailElements.None) return;
        _imbued = element;
        if (element == NailElements.None && !SendsEnd()) return;
        _imbuement = self;
        SendImbued();
    }

    /// <summary>
    /// A player came into this game's room, or this one into a room with players: a lit needle is sent again, so it
    /// shows on this player's copy in their game too (the coating's own message went before they were here).
    /// </summary>
    public static void PlayerEntered() {
        ThrownTool.PlayerEntered();
        if (_imbued != NailElements.None && SendsOnEntry()) SendImbued();
    }

    /// <summary>The coating and its time left (the other games end their copy then, should its end not reach them).</summary>
    private static void SendImbued() {
        if (_send == null || !Sends() || !ImbuesAsSent()) return;
        var left = _imbuement ? Traverse.Create(_imbuement).Field("imbuementTimeLeft").GetValue<float>() : 0f;
        _send([0xff, 0xff, Imbued, (byte) _imbued, ..BitConverter.GetBytes(left)]);
    }

    /// <summary>A player's copy is put back in the pool (they or this player left the room): its coating goes with it.</summary>
    public static void Unimbue(GameObject? playerObject) {
        if (!playerObject || !Coatings.Remove(playerObject!, out var coating)) return;
        if (playerObject!.GetComponent<SpriteFlash>() is { } flash) flash.CancelRepeatingFlash(coating.Flash);
        if (coating.Light) Object.Destroy(coating.Light!.gameObject);
        if (coating.Particles) Object.Destroy(coating.Particles!.gameObject);
    }

    /// <summary>
    /// A player's needle coating on their copy here, as HeroNailImbuement.SetElement draws it on the hero: the
    /// repeating flash, the light (a copy of this game's hero's) and the particles; it ends when told, or after its
    /// time when the end was not heard (that player left the room).
    /// </summary>
    private static void PlayImbued(GameObject playerObject, NailElements element, float left) {
        var imbuement = HeroController.instance ? HeroController.instance.NailImbuement : null;
        if (imbuement == null) return;
        if (!Coatings.TryGetValue(playerObject, out var coating)) Coatings[playerObject] = coating = new Coating();
        var config = element == NailElements.None ? null : imbuement.GetConfig(element);
        if (element == coating.Element) {  // lit again, or sent again for a player who came in: it goes on, its time anew
            if (config != null && left > 0f) MonoBehaviourUtil.Instance.StartCoroutine(EndImbued(playerObject, ++coating.Use, left));
            return;
        }
        coating.Element = element;
        var flash = playerObject.GetComponent<SpriteFlash>();
        var own = Traverse.Create(imbuement);
        if (flash) flash.CancelRepeatingFlash(coating.Flash);
        if (coating.Particles) {
            coating.Particles!.StopParticleSystems();
            Object.Destroy(coating.Particles.gameObject, 5f);
            coating.Particles = null;
        }
        coating.Use++;
        if (element == NailElements.None) {
            if (coating.Light) coating.Light!.FadeTo(0f, own.Field("imbuedHeroLightFadeOutDuration").GetValue<float>());
            return;
        }

        if (config == null) return;
        if (flash && config.HeroFlashing.Amount > Mathf.Epsilon) {
            var look = config.HeroFlashing;
            coating.Flash = flash.Flash(look.Colour, look.Amount, look.TimeUp, look.StayTime, look.TimeDown, 0f,
                repeating: true, 0, 1);
        }
        var light = own.Field("imbuedHeroLightGroup").GetValue<NestedFadeGroupBase>();
        if (!coating.Light && light) {
            var made = Object.Instantiate(light.gameObject, playerObject.transform);
            made.name = light.gameObject.name;
            made.transform.localPosition = light.transform.localPosition;
            coating.Light = made.GetComponent<NestedFadeGroupBase>();
        }
        if (coating.Light) {
            foreach (var sprite in coating.Light!.GetComponentsInChildren<SpriteRenderer>(true)) {
                if (sprite.name == own.Field("imbuedHeroLightRenderer").GetValue<SpriteRenderer>()?.name) {
                    sprite.color = config.ExtraHeroLightColor;
                }
            }
            coating.Light.FadeTo(config.ExtraHeroLightColor.a, own.Field("imbuedHeroLightFadeInDuration").GetValue<float>());
        }
        if (config.HeroParticles) {
            coating.Particles = Object.Instantiate(config.HeroParticles, playerObject.transform);
            // they follow this game's own hero, so another player's fire burned on this one
            if (CoatsTheCopy()) Object.DestroyImmediate(coating.Particles.GetComponent<FollowTransform>());
            coating.Particles.transform.localPosition = Vector3.zero;
            coating.Particles.PlayParticleSystems();
        }
        if (left > 0f) MonoBehaviourUtil.Instance.StartCoroutine(EndImbued(playerObject, coating.Use, left));
    }

    private static IEnumerator EndImbued(GameObject playerObject, int use, float duration) {
        yield return new WaitForSeconds(duration + 1f);
        if (playerObject && Coatings.TryGetValue(playerObject, out var coating) && coating.Use == use) {
            PlayImbued(playerObject, NailElements.None, 0f);
        }
    }

    private static IEnumerator SendSettled(int index, GameObject placed) {
        yield return new WaitForSeconds(0.25f);
        if (_send == null || !placed || !placed.activeInHierarchy || !Sends() || !SnaresAsSent()) yield break;
        var at = placed.transform.position;
        _send([0xff, 0xff, Settled, (byte) (index & 0xff), (byte) (index >> 8), ..BitConverter.GetBytes(at.x),
            ..BitConverter.GetBytes(at.y)]);
    }

    /// <summary>A state's copy that follows the player each frame, moved where its game's settled (SendSettled).</summary>
    private static void PlaySettled(GameObject playerObject, int index, Vector2 at) {
        var fsm = HeroController.instance ? HeroController.instance.toolsFSM : null;
        if (fsm == null || index >= fsm.FsmStates.Length || !Spawned.TryGetValue(playerObject, out var spawned)) return;
        foreach (var setter in fsm.FsmStates[index].Actions.OfType<SetPosition>()) {
            if (!setter.everyFrame || !setter.gameObject.GameObject.UseVariable ||
                !spawned.TryGetValue(setter.gameObject.GameObject.Name, out var made) || !made) continue;
            made.transform.position = new Vector3(at.x, at.y, made.transform.position.z);
        }
    }

    private static void PlaySnare(GameObject playerObject, byte kind, Vector2 at) {
        if (!Snares.TryGetValue(playerObject, out var snares)) return;
        snares.RemoveAll(s => !s || !s.gameObject.activeInHierarchy);
        var snare = snares.OrderBy(s => Vector2.Distance(s.transform.position, at)).FirstOrDefault();
        if (snare == null || Vector2.Distance(snare.transform.position, at) > 2f) return;
        if (kind == SnareEnd) snare.End();
        else if (kind == SnareBlast && SnareEnding(snare) == null) {
            SnareEnding(snare) = snare.StartCoroutine(Traverse.Create(snare).Method("Blast").GetValue<IEnumerator>());
        }
    }

    /// <summary>The twin's switch (pose_tools+yell): false plays no yell of Flintslate's copy here.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool YellsAsSent() => true;

    /// <summary>The twin's switch (pose_tools+poison): false shows none of the Drill's poison overlay here.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsPoison() => true;

    /// <summary>(0.7.1 World, boss_spectate's red on the round) A stop of an effect never switches its copy on.
    /// boss_spectate+stops' twin skips it: a watcher's death sent a stop of the Drill's poison impact, whose copy then
    /// stood drawn (idle) on the hidden watcher, so the other game saw them.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StopsUnseen() => true;

    /// <summary>The twin's switch (pose_tools+spent): false shows no spent cartridge or casing here.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FlingsSpent() => true;

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() => [];

    private static bool Shows(FsmStateAction action) => action.Enabled && action switch {
        ActivateGameObject or PlayParticleEmitter or StopParticleEmitter or PlayParticleEmitterInState
            or SpawnObjectFromGlobalPool or SpawnObjectFromGlobalPoolV2 or RecycleObject or SetSpriteRenderer
            or StopParticleEmittersInChildrenV2 or CallMethodProper { behaviour.Value: nameof(FlintUseEffects) } => true,
        // what a tool leaves (the Snare Setter's spent cartridge, the Silkshots' casings)
        FlingObjectsFromGlobalPool => true,
        Tk2dPlayAnimation play => Effect(play.gameObject, play.clipName),
        Tk2dPlayAnimationWithEvents play => Effect(play.gameObject, play.clipName),
        _ => false
    };

    /// <summary>An effect's own clip: not the pose's sprites, a clip named in the action (not this game's variable).</summary>
    private static bool Effect(FsmOwnerDefault target, FsmString clip) =>
        target.OwnerOption == OwnerDefaultOption.SpecifyGameObject && !clip.UseVariable &&
        !Elsewhere.Contains(target.GameObject.UseVariable ? target.GameObject.Name : target.GameObject.Value?.name);

    /// <summary>
    /// Sends each of those states that shows an effect as it starts, read at the frame's end once its actions ran: its
    /// index, Flintslate's element, how each of its picks went (BoolTestToGameObject: the Plasmium Phial's glow, flash
    /// and spatter, by the Pollip Pouch, whose test the state's own check sets), and each of its checks
    /// (CheckIfToolEquipped: the Drill's "Screw Poison?" leaves before its overlay without the pouch).
    /// </summary>
    public static void HookStates(PlayMakerFSM toolsFsm, Action<byte[]> send) {
        _send = send;
        var states = toolsFsm.FsmStates;
        var element = toolsFsm.FsmVariables.FindFsmEnum("Flint Element");
        for (var i = 0; i < states.Length; i++) {
            if (!ToolSounds.Tools.Any(states[i].Name.StartsWith) || !states[i].Actions.Any(Shows)) continue;
            var index = i;
            var picks = states[i].Actions.OfType<BoolTestToGameObject>().Take(8).ToArray();
            var checks = states[i].Actions.OfType<FSMUtility.CheckFsmStateAction>().Take(8).ToArray();
            var fling = states[i].Actions.OfType<FlingObjectsFromGlobalPool>().FirstOrDefault();
            var flints = states[i].Actions.Any(a => a is CallMethodProper { behaviour.Value: nameof(FlintUseEffects) });
            // what its SetPosition placed of what the state spawned (the Snare Setter's trap, its landing glow): sent
            // where it lies at the frame's end, as its game placed it
            var placed = new GameObject?[1];
            var stored = states[i].Actions.OfType<SpawnObjectFromGlobalPool>().Select(s => s.storeObject.Name).ToHashSet();
            var place = Array.FindIndex(states[i].Actions, a => a is SetPosition p &&
                p.gameObject.OwnerOption == OwnerDefaultOption.SpecifyGameObject && p.gameObject.GameObject.UseVariable &&
                stored.Contains(p.gameObject.GameObject.Name));
            if (place >= 0) {
                var setter = (SetPosition) states[i].Actions[place];
                var target = setter.gameObject.GameObject;
                FsmStateActionInjector.Inject(states[i], _ => {
                    placed[0] = target.Value;
                    // one that follows the hero each frame (the Snare Setter's landing glow): sent again once she settled
                    if (setter.everyFrame && placed[0]) MonoBehaviourUtil.Instance.StartCoroutine(SendSettled(index, placed[0]!));
                }, place + 1, Hook);
            }
            FsmStateActionInjector.Inject(states[i], _ => {
                placed[0] = null;
                if (!Sends()) return;
                // Flintslate's yells roll their own chance (PlayRandomAudioEvent): each table's pick, cleared to read
                var cleared = flints ? FlintTables(toolsFsm).ToDictionary(t => t, t => ToolSounds.LastPick(t))
                    : new Dictionary<RandomAudioClipTable, AudioClip?>();
                foreach (var table in cleared.Keys) ToolSounds.LastPick(table) = null;
                byte? early = null;
                if (!PicksAtEnd()) {
                    early = 0;
                    for (var k = 0; k < picks.Length; k++) {
                        if (picks[k].Test.Value == picks[k].ExpectedValue.Value) early |= (byte) (1 << k);
                    }
                }
                MonoBehaviourUtil.Instance.StartCoroutine(SendAtEnd(index, element, picks, checks, early,
                    flints ? toolsFsm.FsmVariables.FindFsmGameObject(FlintObject) : null, cleared, placed, fling, send));
            }, 0, Hook);
        }
    }

    private static IEnumerator SendAtEnd(int index, FsmEnum? element, BoolTestToGameObject[] picks,
        FSMUtility.CheckFsmStateAction[] checks, byte? early, FsmGameObject? flint,
        Dictionary<RandomAudioClipTable, AudioClip?> cleared, GameObject?[] placed,
        FlingObjectsFromGlobalPool? fling, Action<byte[]> send) {
        yield return new WaitForEndOfFrame();
        byte picked = 0, checkedTrue = 0, yelled = 0;
        var yells = Yells(flint?.Value);
        for (var k = 0; k < yells.Length; k++) {
            if (ToolSounds.LastPick(EventTable(yells[k])!) != null) yelled |= (byte) (1 << k);
        }
        foreach (var pair in cleared) {
            if (ToolSounds.LastPick(pair.Key) == null) ToolSounds.LastPick(pair.Key) = pair.Value;
        }
        for (var k = 0; k < picks.Length; k++) {
            if (picks[k].TrueGameObject.Value && picks[k].StoreResult.Value == picks[k].TrueGameObject.Value) {
                picked |= (byte) (1 << k);
            }
        }
        for (var k = 0; k < checks.Length; k++) {
            if (checks[k].IsTrue) checkedTrue |= (byte) (1 << k);
        }
        // a state that flings a spent cartridge or casing (never one of Flintslate's) sends the angle its game chose, in
        // steps of 2 degrees, in the element's place
        var third = fling != null ? (int) (Mathf.Repeat(fling.angleMin.Value, 360f) / 2f)
            : element?.Value is { } e ? Convert.ToInt32(e) : 0;
        byte[] info = [(byte) (index & 0xff), (byte) (index >> 8), (byte) third,
            early ?? picked, checkedTrue, yelled];
        var at = placed[0] ? placed[0]!.transform.position : (Vector3?) null;
        send(at is { } atPlace && SnaresAsSent()
            ? [..info, ..BitConverter.GetBytes(atPlace.x), ..BitConverter.GetBytes(atPlace.y)] : info);
    }

    /// <summary>Stops a player's effects that play in their state only: its pose ended (ToolPose).</summary>
    public static void StopInState(GameObject playerObject) {
        if (!InState.TryGetValue(playerObject, out var running)) return;
        foreach (var particles in running) {
            if (particles) particles.Stop();
        }
        running.Clear();
    }

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        if (effectInfo is { Length: 8 } && (effectInfo[0] | effectInfo[1] << 8) == SnareIndex && effectInfo[2] == Imbued) {
            PlayImbued(playerObject, (NailElements) effectInfo[3], BitConverter.ToSingle(effectInfo, 4));
            return;
        }
        if (effectInfo is { Length: 13 } && (effectInfo[0] | effectInfo[1] << 8) == SnareIndex && effectInfo[2] == Settled) {
            PlaySettled(playerObject, effectInfo[3] | effectInfo[4] << 8,
                new Vector2(BitConverter.ToSingle(effectInfo, 5), BitConverter.ToSingle(effectInfo, 9)));
            return;
        }
        if (effectInfo is { Length: 11 } && (effectInfo[0] | effectInfo[1] << 8) == SnareIndex) {
            PlaySnare(playerObject, effectInfo[2],
                new Vector2(BitConverter.ToSingle(effectInfo, 3), BitConverter.ToSingle(effectInfo, 7)));
            return;
        }
        if (effectInfo is not { Length: 6 or 14 } || !HeroController.instance) return;
        Vector2? placed = effectInfo.Length == 14
            ? new Vector2(BitConverter.ToSingle(effectInfo, 6), BitConverter.ToSingle(effectInfo, 10)) : null;
        var fsm = HeroController.instance.toolsFSM;
        var index = effectInfo[0] | effectInfo[1] << 8;
        if (fsm == null || index >= fsm.FsmStates.Length) return;
        StopInState(playerObject);

        // the picks as its game made them, kept here per player (a later state uses an earlier one's, as Syringe Hit
        // plays the glow Syringe Antic picked): this game's own tool FSM keeps its own variables
        if (!Picks.TryGetValue(playerObject, out var picked)) Picks[playerObject] = picked = new();
        var pick = 0;
        foreach (var action in fsm.FsmStates[index].Actions) {
            if (action is not BoolTestToGameObject test || pick >= 8) continue;
            picked[test.StoreResult.Name] = ((effectInfo[3] & 1 << pick++) != 0 ? test.TrueGameObject : test.FalseGameObject).Value;
        }

        if (!Spawned.TryGetValue(playerObject, out var spawned)) Spawned[playerObject] = spawned = new();
        var points = new Dictionary<string, Vector3>();

        GameObject? CopyOf(FsmOwnerDefault target) => ToolEffects.CopyOf(fsm, target, picked, playerObject);
        GameObject? Prefab(FsmGameObject prefab) =>
            prefab.UseVariable && picked.TryGetValue(prefab.Name, out var chosen) ? chosen : prefab.Value;
        // a copy this player's states spawned, named by its variable
        GameObject? Made(FsmOwnerDefault target) => target.OwnerOption == OwnerDefaultOption.SpecifyGameObject &&
                                                    target.GameObject.UseVariable &&
                                                    spawned.TryGetValue(target.GameObject.Name, out var made) && made
            ? made : null;
        void Store(FsmGameObject store, GameObject? made) {
            if (made != null && !string.IsNullOrEmpty(store.Name)) spawned[store.Name] = made;
        }
        ParticleSystem? Particles(FsmOwnerDefault target) => CopyOf(target) is { } copy
            ? (copy.activeSelf ? copy : Shown(copy)).GetComponent<ParticleSystem>() : null;
        // a stop acts on a copy that plays: one it switched on stood drawn on a player whose death sent it (a watcher)
        ParticleSystem? Playing(FsmOwnerDefault target) => !StopsUnseen() ? Particles(target)
            : CopyOf(target) is { activeSelf: true } copy ? copy.GetComponent<ParticleSystem>() : null;

        var check = 0;
        var yell = false;
        foreach (var action in fsm.FsmStates[index].Actions) {
            // a check that sent an event left the state there in its game: the actions after it never ran
            if (action is FSMUtility.CheckFsmStateAction test && check < 8 &&
                ((effectInfo[4] & 1 << check++) != 0 ? test.trueEvent : test.falseEvent) != null) break;
            if (!action.Enabled) continue;
            switch (action) {
                case ActivateGameObject activate when CopyOf(activate.gameObject) is { } copy:
                    copy.SetActive(activate.activate.Value);
                    break;
                case Tk2dPlayAnimation play when Effect(play.gameObject, play.clipName) && CopyOf(play.gameObject) is { } copy:
                    Animate(copy, play.clipName.Value);
                    break;
                case Tk2dPlayAnimationWithEvents play when Effect(play.gameObject, play.clipName) && CopyOf(play.gameObject) is { } copy:
                    Animate(copy, play.clipName.Value);
                    break;
                case PlayParticleEmitter play when Particles(play.gameObject) is { } particles:
                    if (play.emit.Value > 0) particles.Emit(play.emit.Value);
                    else {
                        if (play.resetIfPlaying && particles.isPlaying) particles.Stop();
                        particles.Play();
                    }
                    break;
                case PlayParticleEmitterInState play when Particles(play.gameObject) is { } particles:
                    particles.Play();
                    if (!InState.TryGetValue(playerObject, out var running)) InState[playerObject] = running = [];
                    running.Add(particles);
                    break;
                case StopParticleEmitter stop when Playing(stop.gameObject) is { } particles:
                    particles.Stop();
                    break;
                case SpawnObjectFromGlobalPool spawn:
                    Store(spawn.storeObject, Spawn(spawn.storeObject.Name == FlintObject
                            ? FlintPrefab(fsm, (NailElements) effectInfo[2]) : Prefab(spawn.gameObject),
                        spawn.spawnPoint, spawn.position, spawn.rotation, playerObject));
                    break;
                case SpawnObjectFromGlobalPoolV2 spawn:
                    var spawnedV2 = Spawn(Prefab(spawn.gameObject), spawn.spawnPoint, spawn.position, spawn.rotation,
                        playerObject);
                    // one parented to the hero (the Snare Setter's dive effect) falls with that player
                    if (spawnedV2 && spawn.setParent.Value == HeroController.instance.gameObject) {
                        spawnedV2!.transform.SetParent(playerObject.transform, true);
                    }
                    Store(spawn.storeObject, spawnedV2);
                    break;
                case FlingObjectsFromGlobalPool fling when FlingsSpent():
                    if (Spawn(fling.gameObject.Value, fling.spawnPoint, fling.position, new FsmVector3 { UseVariable = true },
                            playerObject) is { } spent && spent.TryGetComponent<Rigidbody2D>(out var body)) {
                        var angle = effectInfo[2] * 2f * Mathf.Deg2Rad;
                        body.linearVelocity = UnityEngine.Random.Range(fling.speedMin.Value, fling.speedMax.Value) *
                                              new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    }
                    break;
                case RecycleObject recycle when recycle.gameObject.UseVariable &&
                                                spawned.TryGetValue(recycle.gameObject.Name, out var made) && made:
                    if (made.activeSelf) made.Recycle();
                    spawned.Remove(recycle.gameObject.Name);
                    break;
                case TransformPoint point when point.gameObject.OwnerOption == OwnerDefaultOption.SpecifyGameObject &&
                                               point.gameObject.GameObject.Value == HeroController.instance.gameObject:
                    // the hero's own point: the same point on the player
                    points[point.storeResult.Name] = playerObject.transform.TransformPoint(point.localPosition.Value);
                    break;
                case SetVector3XYZ set when points.TryGetValue(set.vector3Variable.Name, out var at):
                    if (!set.vector3Value.IsNone) at = set.vector3Value.Value;
                    if (!set.x.IsNone) at.x = set.x.Value;
                    if (!set.y.IsNone) at.y = set.y.Value;
                    if (!set.z.IsNone) at.z = set.z.Value;
                    points[set.vector3Variable.Name] = at;
                    break;
                case SetPosition place when Made(place.gameObject) is { } made &&
                                            (place.vector.IsNone || points.ContainsKey(place.vector.Name)):
                    var to = place.vector.IsNone ? made.transform.position : points[place.vector.Name];
                    if (!place.x.IsNone) to.x = place.x.Value;
                    if (!place.y.IsNone) to.y = place.y.Value;
                    if (!place.z.IsNone) to.z = place.z.Value;
                    // where its game placed it, sent: this game's copy of the player stands where it was a moment ago
                    if (placed is { } sent) (to.x, to.y) = (sent.x, sent.y);
                    made.transform.position = to;
                    break;
                case FindChild find when Made(find.gameObject) is { } made && made.transform.Find(find.childName.Value) is { } child:
                    spawned[find.storeResult.Name] = child.gameObject;
                    break;
                case SetSpriteRenderer render when Made(render.gameObject) is { } made &&
                                                   made.TryGetComponent<SpriteRenderer>(out var sprite):
                    sprite.enabled = render.active.Value;
                    break;
                case StopParticleEmittersInChildrenV2 stop when Made(stop.Target) is { } made:
                    foreach (var particles in made.GetComponentsInChildren<ParticleSystem>()) particles.Stop(false, stop.StopBehaviour);
                    break;
                case CallMethodProper { behaviour.Value: nameof(FlintUseEffects) } call:
                    Flint(call.methodName.Value, (NailElements) effectInfo[2], playerObject);
                    yell = true;
                    break;
            }
        }
        if (yell) Yell(playerObject, effectInfo[5]);
    }

    private static GameObject Shown(GameObject copy) {
        copy.SetActive(true);
        return copy;
    }

    /// <summary>As the game plays a clip: an effect switched off plays it unseen (the Drill's overlay without the pouch).</summary>
    private static void Animate(GameObject copy, string clip) {
        if (copy.TryGetComponent<tk2dSpriteAnimator>(out var animator) && animator.GetClipByName(clip) is { } found) {
            animator.Play(found, 0f, found.fps);
        }
    }

    /// <summary>
    /// This player's copy of an effect under this game's own hero, made on the player at the same place; a target the
    /// state picked (<paramref name="picked"/>) as its sender's game picked it.
    /// </summary>
    private static GameObject? CopyOf(PlayMakerFSM fsm, FsmOwnerDefault target, Dictionary<string, GameObject?> picked,
        GameObject playerObject) {
        var original = target.OwnerOption == OwnerDefaultOption.SpecifyGameObject && target.GameObject.UseVariable &&
                       picked.TryGetValue(target.GameObject.Name, out var chosen)
            ? chosen
            : fsm.Fsm.GetOwnerDefaultTarget(target);
        var hero = HeroController.instance.transform;
        if (original == null || original == fsm.gameObject || !original.transform.IsChildOf(hero) ||
            Elsewhere.Contains(original.name) || Poison.Contains(original.name) && !ShowsPoison()) return null;
        if (!Copies.TryGetValue(playerObject, out var copies)) Copies[playerObject] = copies = new();
        if (copies.TryGetValue(original, out var made) && made) return made;

        made = Object.Instantiate(RemoteToolCopy.PrefabFor(original), playerObject.transform);
        made.SetActive(false);
        made.transform.localPosition = hero.InverseTransformPoint(original.transform.position);
        made.transform.localRotation = original.transform.localRotation;
        made.transform.localScale = original.transform.localScale; // as ToolPose's copies
        return copies[original] = made;
    }

    private static GameObject? Spawn(GameObject? prefab, FsmGameObject spawnPoint, FsmVector3 position, FsmVector3 rotation,
        GameObject playerObject) {
        if (prefab == null || Shots.Contains(prefab.name)) return null;

        var hero = HeroController.instance.gameObject;
        var at = playerObject.transform.position;
        Vector3 euler;
        if (spawnPoint.Value != null) {
            // the hero's own spawn point: the same place on the player
            at = spawnPoint.Value == hero ? at
                : playerObject.transform.TransformPoint(hero.transform.InverseTransformPoint(spawnPoint.Value.transform.position));
            if (!position.IsNone) at += position.Value;
            euler = !rotation.IsNone ? rotation.Value : spawnPoint.Value.transform.eulerAngles;
        } else {
            at = playerObject.transform.position + (position.IsNone ? Vector3.zero : position.Value);
            euler = rotation.IsNone ? Vector3.zero : rotation.Value;
        }

        var copyPrefab = RemoteToolCopy.PrefabFor(prefab);
        // its yells play as its sender's game rolled them (Yell), never on their own roll here
        foreach (var own in Yells(copyPrefab)) own.enabled = false;
        var copy = copyPrefab.Spawn(at);
        copy.transform.eulerAngles = euler;
        if (copy.TryGetComponent<SilkSnare>(out var snare)) {
            if (!Snares.TryGetValue(playerObject, out var snares)) Snares[playerObject] = snares = [];
            snares.Add(snare);
        }
        if (copy.TryGetComponent<FlintUseEffects>(out var flint)) {
            FlintHero(flint) = playerObject.transform;
            Flints[playerObject] = flint;
        }
        return copy;
    }

    /// <summary>Flintslate's effect as its game picked it ("Set Fire Flint"): fire, or poison with the Pollip Pouch.</summary>
    private static GameObject? FlintPrefab(PlayMakerFSM fsm, NailElements element) {
        var picks = fsm.Fsm.GetState(FlintState)?.Actions.OfType<SetGameObject>().ToList();
        if (picks is not { Count: > 0 }) return null;
        return (element == NailElements.Poison && picks.Count > 1 ? picks[1] : picks[0]).gameObject.Value;
    }

    private static readonly AccessTools.FieldRef<PlayRandomAudioEvent, RandomAudioClipTable?> EventTable =
        AccessTools.FieldRefAccess<PlayRandomAudioEvent, RandomAudioClipTable?>("table");

    /// <summary>An effect's sounds that roll a table (Flintslate's yell), in the same order in every game.</summary>
    private static PlayRandomAudioEvent[] Yells(GameObject? effect) => effect
        ? effect!.GetComponentsInChildren<PlayRandomAudioEvent>(true).Where(e => EventTable(e) != null).Take(8).ToArray()
        : [];

    private static IEnumerable<RandomAudioClipTable> FlintTables(PlayMakerFSM fsm) =>
        new[] { NailElements.Fire, NailElements.Poison }.SelectMany(e => Yells(FlintPrefab(fsm, e)))
            .Select(e => EventTable(e)!).Distinct();

    /// <summary>The yells of this player's Flintslate copy its sender's game played (bits), forced as they were picked.</summary>
    private static void Yell(GameObject playerObject, byte played) {
        if (played == 0 || !YellsAsSent() || !Flints.TryGetValue(playerObject, out var flint) || !flint) return;
        var yells = Yells(flint.gameObject);
        for (var k = 0; k < yells.Length; k++) {
            if ((played & 1 << k) == 0) continue;
            var t = Traverse.Create(yells[k]);
            if (t.Field("useOwnAudio").GetValue<bool>()) t.Field("myAudioSource").SetValue(yells[k].GetComponent<AudioSource>());
            var force = t.Field("forcePlay").GetValue<bool>();
            t.Field("forcePlay").SetValue(true);
            yells[k].Play();
            t.Field("forcePlay").SetValue(force);
        }
    }

    private static readonly AccessTools.FieldRef<FlintUseEffects, Transform?> FlintHero =
        AccessTools.FieldRefAccess<FlintUseEffects, Transform?>("hero");

    /// <summary>
    /// Flintslate's effect's step on this player's copy: as the game's own, but on that player (its copy follows the
    /// player as its hero), and with no frost taken from this game's hero (SetPt2 takes it from HeroController.instance).
    /// </summary>
    private static void Flint(string method, NailElements element, GameObject playerObject) {
        if (!Flints.TryGetValue(playerObject, out var flint) || !flint || !flint.gameObject.activeInHierarchy) return;
        var t = Traverse.Create(flint);
        switch (method) {
            case nameof(FlintUseEffects.SetGroup):
                FlintHero(flint) = playerObject.transform;
                flint.SetGroup(element);
                break;
            case nameof(FlintUseEffects.SetPt1):
                flint.SetPt1();
                break;
            case nameof(FlintUseEffects.SetPt2):
                t.Field("pt1").GetValue<GameObject?>()?.SetActive(false);
                t.Field("pt2").GetValue<GameObject?>()?.SetActive(true);
                if (t.Field("currentGroup").GetValue() is { } group) {
                    Traverse.Create(group).Method("StopPt1").GetValue();
                    Traverse.Create(group).Method("StartPt2").GetValue();
                }
                break;
            case nameof(FlintUseEffects.SetEnd):
                flint.SetEnd();
                break;
        }
    }
}
