using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using SSMP.Game.Client.Entity.Component;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// The effects an enemy shows or plays for the players around it: its name card, its roar burst, camera shakes,
/// sounds and voice lines. They send no data: the copy runs them from its own action's settings.
/// </summary>
internal static partial class EntityFsmActions {
    #region DisplayBossTitle

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DisplayBossTitle action) =>
        !string.IsNullOrEmpty(action.bossTitle.Value);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DisplayBossTitle action) => action.OnEnter();

    #endregion

    #region StartRoarEmitter

    /// <summary>
    /// Builds network data from the FSM action: for its rings, or (coop) for its lock alone; nothing when the game's own
    /// roar found no spawn point and did nothing (a Song Golem whose Init had not found its Roar Point: the scene host's
    /// hero stayed free, the copy's roar locked the other's, 0.3.20's roar_lock).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StartRoarEmitter action) {
        if (action.Fsm?.GetOwnerDefaultTarget(action.spawnPoint) == null ||
            !RoarLock.Sends(action.noVisualEffect.Value, action.stunHero.Value)) {
            return false;
        }

        // (coop) whether the scene host's own hero took the lock, read after the game's own action ran: the copy locks
        // only then, so it follows the game's own conditions (the Crawfather's Roar from his background idle left the
        // scene host's hero free while the copy's locked the other's, 0.3.20's roar_lock)
        data.Packet.Write(RoarLock.HostLocked(action.stunHero.Value, action.delay.Value >= 0.001f, HeroInRoarLock()));
        return true;
    }

    /// <summary>
    /// (0.7 sounds A, print only; on the final build's removal list) which way a copied roar went and the camera emitter's
    /// FSM state before and after its event: Moorwing's Rage Roar Antic once played no roar_wave_generic_new in the
    /// friend's game after its copied StartRoarEmitter (a test PC's round read, 2026-12-11_142501-sweep; 776 plays with
    /// none missed in the main PC's runs), and nothing logged why.
    /// </summary>
    private static void RoarPrint(StartRoarEmitter action, Transform emitter, string way, string before) =>
        Logger.Info($"(coop) copied roar: {way} from {action.Fsm?.GameObjectName} {action.State?.Name}, emitter " +
                    $"{(emitter != null ? emitter.name : "none")} " +
                    (before != null ? $"{before} -> {EmitterState(emitter)}" : EmitterState(emitter)));

    /// <summary>(0.7 sounds A, print only) The emitter's FSMs' active states, or "no FSM".</summary>
    private static string EmitterState(Transform emitter) {
        if (emitter == null) return "none";
        var fsms = emitter.GetComponents<PlayMakerFSM>();
        return fsms.Length == 0 ? "no FSM" : string.Join("/", fsms.Select(f => $"{f.FsmName}:{f.ActiveStateName}"));
    }

    /// <summary>(coop) Whether this game's hero is in a roar lock (its Roar and Wound States out of Idle).</summary>
    private static bool HeroInRoarLock() =>
        global::HeroController.SilentInstance is { } hero &&
        PlayMakerFSM.FindFsmOnGameObject(hero.gameObject, "Roar and Wound States") is { } roar &&
        roar.ActiveStateName != "Idle";

    /// <summary>
    /// The ends of the lasting roars the copies started that nothing has ended yet, which a copied StopRoarEmitter runs
    /// (else each would send its END later, when its copy goes, and cut whatever rings are on then).
    /// </summary>
    private static readonly List<System.Action> PendingRoarEnds = new();

    /// <summary>(coop) The roar locks this game's hero took from copies' roars that nothing has ended yet.</summary>
    private static readonly List<System.Action> PendingRoarLocks = new();

    /// <summary>
    /// Applies network data to the FSM action: the roar's rings as the scene host's: a burst, or rings that go on
    /// ("START") until the scene host's state ends (for an action that stops on exit), a copied StopRoarEmitter, or the
    /// copy going (it left the room, or this game took it over), so no other room keeps them. A delayed roar comes only
    /// while the state lasts, as the game's, and none from a copy already gone. (coop) A stunning roar locks the local hero
    /// as the game's own does (ROAR WOUND CANCEL, then its ROAR ENTER), and the lock ends with the roar's own end: the
    /// scene host's state exit (stopOnExit), a copied StopRoarEmitter, or the copy going; if none comes, at
    /// RoarLock.TimeoutS; only the latest lock's end frees the hero. Before, the local hero was not stunned, since that end was not followed: the other player's
    /// Hornet moved through every boss's roar and never struck the intro pose (0.3.20's intro_pose).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StartRoarEmitter action) {
        var hostLocked = data == null || data.Packet.ReadBool();  // read first: written with every roar sent
        var cameras = global::GameManager.instance != null ? global::GameManager.instance.gameCams : null;
        var emitter = cameras != null
            ? cameras.transform.Find(action.isSmall.Value ? "Roar Wave Emitter Small" : "Roar Wave Emitter")
            : null;
        var spawnPoint = action.Fsm?.GetOwnerDefaultTarget(action.spawnPoint);
        if (emitter == null || spawnPoint == null) {
            RoarPrint(action, emitter, emitter == null ? "no emitter" : "no spawn point", null);
            return;
        }

        var locks = action.stunHero.Value && hostLocked && RoarLock.Follows();
        if (locks && global::HeroController.SilentInstance is { } wounded) {
            FSMUtility.SendEventToGameObject(wounded.gameObject, "ROAR WOUND CANCEL");
        }

        if (action.delay.Value < 0.001f) {
            Roar();
        } else {
            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(DelayRoar())
            }.Register();
        }

        IEnumerator DelayRoar() {
            yield return new WaitForSeconds(action.delay.Value);

            if (emitter != null && spawnPoint != null) {
                Roar();
            }
        }

        void Roar() {
            if (CopyGone(action)) {
                RoarPrint(action, emitter, "the copy went", null);
                return;
            }

            var position = spawnPoint.transform.position;
            emitter.position = new Vector3(position.x, position.y, 0f);
            if (locks) {
                Lock();
            }

            if (action.noVisualEffect.Value) {
                RoarPrint(action, emitter, "no visual effect", null);
                return;
            }

            var before = EmitterState(emitter);
            if (!Lasting(action)) {
                FSMUtility.SendEventToGameObject(emitter.gameObject, "BURST");
                RoarPrint(action, emitter, "BURST", before);
                return;
            }

            FSMUtility.SendEventToGameObject(emitter.gameObject, "START");
            RoarPrint(action, emitter, "START", before);
            var ended = false;
            MonoBehaviourUtil.Instance.OnUpdateEvent += Watch;
            PendingRoarEnds.Add(End);
            if (action.stopOnExit) {
                new ActionInState { Fsm = action.Fsm, StateName = action.State.Name, ExitAction = End }.Register();
            }

            void Watch() {
                if (CopyGone(action)) End();
            }

            void End() {
                if (ended) return;
                ended = true;
                MonoBehaviourUtil.Instance.OnUpdateEvent -= Watch;
                PendingRoarEnds.Remove(End);
                if (emitter != null) FSMUtility.SendEventToGameObject(emitter.gameObject, "END");
            }
        }

        // (coop) The local hero locked as the game's own roar locks it, until the roar's own end or the timeout
        void Lock() {
            if (global::HeroController.SilentInstance is not { } hero) {
                return;
            }

            var sent = RoarLock.EnterEvent(action.roarBurst.Value, action.forceThroughBind.Value);
            FSMUtility.SendEventToGameObject(hero.gameObject, sent);
            Logger.Info($"(coop) roar lock: {sent} from {action.Fsm?.GameObjectName} {action.State?.Name}");
            var hold = new RoarLock(Time.unscaledTime);
            PendingRoarLocks.Add(EndByRoar);
            MonoBehaviourUtil.Instance.OnUpdateEvent += WatchLock;
            if (action.stopOnExit) {
                new ActionInState { Fsm = action.Fsm, StateName = action.State.Name, ExitAction = EndByRoar }.Register();
            }

            void WatchLock() {
                if (CopyGone(action) ? hold.End() : hold.Tick(Time.unscaledTime)) {
                    Exit(CopyGone(action) ? "the copy went" : $"the timeout ({RoarLock.TimeoutS:0} s)");
                }
            }

            void EndByRoar() {
                if (RoarLock.EndsWithRoar() && hold.End()) {
                    Exit("the roar's end");
                }
            }

            void Exit(string how) {
                MonoBehaviourUtil.Instance.OnUpdateEvent -= WatchLock;
                PendingRoarLocks.Remove(EndByRoar);
                Logger.Info($"(coop) roar lock ended by {how}: {action.Fsm?.GameObjectName} {action.State?.Name}" +
                            (hold.Frees ? "" : " (a later roar's lock holds the hero)"));
                if (hold.Frees && global::HeroController.SilentInstance is { } h) {
                    FSMUtility.SendEventToGameObject(h.gameObject, "ROAR EXIT");
                }
            }
        }
    }

    /// <summary>
    /// Whether a roar's rings go on until it ends (the game's "START"), not one burst: the main roars of Act 1's bosses
    /// do (the Bell Beast's, the Widow's screams, the Last Judge's), and the copy's single burst left the other players
    /// one flash where the host saw rings.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool Lasting(StartRoarEmitter action) => !action.roarBurst.Value;

    #endregion

    #region StartRoarEmitterV2

    /// <summary>(coop, 0.7.3) The same roar as the first action, for its copy: the Huge Gull's summons showed no rings.</summary>
    private static StartRoarEmitter AsFirst(StartRoarEmitterV2 action) {
        // shortcut: noRecoil is left out (no entity's roar sets it); set the hero's Push Strength as the game does if one will
        var first = new StartRoarEmitter {
            spawnPoint = action.spawnPoint, delay = action.delay, stunHero = action.stunHero, roarBurst = action.roarBurst,
            isSmall = action.isSmall, noVisualEffect = action.noVisualEffect, forceThroughBind = action.forceThroughBind,
            stopOnExit = action.stopOnExit
        };
        first.Init(action.State);
        return first;
    }

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StartRoarEmitterV2 action) =>
        CopiesSecondRoar() && GetNetworkDataFromAction(data, AsFirst(action));

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StartRoarEmitterV2 action) =>
        ApplyNetworkDataFromAction(data, AsFirst(action));

    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool CopiesSecondRoar() => true;

    #endregion

    #region StopRoarEmitter

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopRoarEmitter action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the lasting roars' rings end, as the scene host's did (both emitters, as
    /// the action does, and the copies' roars still waiting for an end; a delayed stop only while the state lasts, as the
    /// game's); (coop) and the local hero's locks from copies' roars end, as the game's ROAR EXIT ends its own.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopRoarEmitter action) {
        if (action.delay.Value < 0.001f) {
            Stop();
        } else {
            new ActionInState {
                Fsm = action.Fsm,
                StateName = action.State.Name,
                Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(DelayStop())
            }.Register();
        }

        IEnumerator DelayStop() {
            yield return new WaitForSeconds(action.delay.Value);

            Stop();
        }

        void Stop() {
            foreach (var end in PendingRoarEnds.ToArray()) end();
            foreach (var end in PendingRoarLocks.ToArray()) end();

            var cameras = global::GameManager.instance != null ? global::GameManager.instance.gameCams : null;
            if (cameras == null) return;

            foreach (var name in new[] { "Roar Wave Emitter", "Roar Wave Emitter Small" }) {
                if (cameras.transform.Find(name) is { } emitter) FSMUtility.SendEventToGameObject(emitter.gameObject, "END");
            }
        }
    }

    #endregion

    #region DoCameraShake

    /// <summary>Builds network data from the FSM action: none for this game's hero's own hit feedback (HitFeedback).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShake action) => !OwnHitFeedback(action);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShake action) {
        if (action.Camera.Value is not CameraManagerReference camera || action.Profile.Value is not CameraShakeProfile profile) {
            return;
        }

        // As the action itself: no shake for something off this player's screen
        var visible = action.VisibleRenderer.GetSafe(action);
        if (visible != null && visible.GetComponent<Renderer>() is { } renderer && !renderer.isVisible) {
            return;
        }

        if (action.Delay.Value <= 0f) {
            Shake();
        } else {
            MonoBehaviourUtil.Instance.StartCoroutine(DelayShake());
        }

        IEnumerator DelayShake() {
            yield return new WaitForSeconds(action.Delay.Value);

            // (coop, 0.7.3) as the game's own, it ends with its enemy: not in the room this player has gone to since
            if (action.Owner != null) Shake();
        }

        void Shake() => camera.DoShake(profile, action.Owner, action.DoFreeze.Value);
    }

    /// <summary>Whether a flash or shake is this game's hero's own hit feedback, kept from the copies (HitFeedback).</summary>
    private static bool OwnHitFeedback(FsmStateAction action) => KeepsHitFeedbackHome() && action.State != null &&
        HitFeedback.IsOwn(action.State.Actions.Select(a => (a.GetType().Name, a.Enabled)));

    /// <summary>The switch: skipped in a twin, a hit's own flash and shakes are sent to the copies, as before C8.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsHitFeedbackHome() => true;

    #endregion

    #region DoCameraShakeRepeating

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeating action) => true;

    /// <summary>
    /// Applies network data to the FSM action: a shake after its delay and then every repeat delay, as the action does
    /// every frame in the scene host's game, until the host's FSM leaves the state.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeating action) {
        if (action.Camera.Value is not CameraManagerReference camera || action.Profile.Value is not CameraShakeProfile profile) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Repeating = action,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat())
        }.Register();
        return;

        IEnumerator Repeat() {
            if (action.Delay.Value > 0f) {
                yield return new WaitForSeconds(action.Delay.Value);
            }

            for (var i = 0; RepeatedShakes.Continues(i, action.Fsm.GameObject != null); i++) {
                var target = action.Target.GetSafe(action);
                if (!action.MaxCameraDistance.IsNone && target != null) {
                    camera.DoShakeInRange(
                        profile, action.Owner, action.MaxCameraDistance.Value, target.transform.position,
                        action.DoFreeze.Value
                    );
                } else {
                    camera.DoShake(profile, action.Owner, action.DoFreeze.Value);
                }

                if (action.RepeatDelay.Value <= 0f) {
                    yield break;
                }

                yield return new WaitForSeconds(action.RepeatDelay.Value);
            }
        }
    }

    #endregion

    #region DoCameraShakeV2, V3, V4 and RepeatingV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV2 action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the shake as the action makes it. Uncopied, the Savage Beastfly's wall
    /// slam (and every other boss's later-version shake: 775 actions in the room dumps) shook only the scene host's
    /// screen.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV2 action) =>
        ShakeLater(action, action.Camera, action.Profile, action.Target, action.MaxCameraDistance, action.DoFreeze, true,
            action.Delay, action.CancelOnExit);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV3 action) => true;

    /// <summary>Applies network data to the FSM action: as V2, with no shake for something off this player's screen.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV3 action) {
        var visible = action.VisibleRenderer.GetSafe(action);
        if (visible != null && visible.GetComponent<Renderer>() is { } renderer && !renderer.isVisible) {
            return;
        }

        ShakeLater(action, action.Camera, action.Profile, null, null, action.DoFreeze, action.Vibrate.Value, action.Delay,
            action.cancelOnExit);
    }

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV4 action) => true;

    /// <summary>Applies network data to the FSM action: as V2, with or without vibration.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeV4 action) =>
        ShakeLater(action, action.Camera, action.Profile, action.Target, action.MaxCameraDistance, action.DoFreeze,
            action.vibrate.Value, action.Delay, action.CancelOnExit);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeatingV2 action) => true;

    /// <summary>
    /// Applies network data to the FSM action: a shake after its delay and then every repeat delay until the host's FSM
    /// leaves the state, as DoCameraShakeRepeating's copy, with or without vibration.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoCameraShakeRepeatingV2 action) {
        if (action.Camera.Value is not CameraManagerReference camera || action.Profile.Value is not CameraShakeProfile profile) {
            return;
        }

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Repeating = action,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Repeat())
        }.Register();
        return;

        IEnumerator Repeat() {
            if (action.Delay.Value > 0f) {
                yield return new WaitForSeconds(action.Delay.Value);
            }

            for (var i = 0; RepeatedShakes.Continues(i, action.Fsm.GameObject != null); i++) {
                Shake(camera, profile, action, action.Target, action.MaxCameraDistance, action.DoFreeze.Value,
                    action.vibrate.Value);
                if (action.RepeatDelay.Value <= 0f) {
                    yield break;
                }

                yield return new WaitForSeconds(action.RepeatDelay.Value);
            }
        }
    }

    /// <summary>
    /// A copied shake of the later versions: after its delay (none if its state ends first and it cancels on exit),
    /// in range of its target if it has a range, else this player's camera shakes.
    /// </summary>
    private static void ShakeLater(FsmStateAction action, FsmObject cameraField, FsmObject profileField,
        FsmOwnerDefault? target, FsmVector2? range, FsmBool doFreeze, bool vibrate, FsmFloat delay, bool cancelOnExit) {
        if (cameraField.Value is not CameraManagerReference camera || profileField.Value is not CameraShakeProfile profile) {
            return;
        }

        if (delay.Value <= 0f) {
            Shake(camera, profile, action, target, range, doFreeze.Value, vibrate);
            return;
        }

        var routine = MonoBehaviourUtil.Instance.StartCoroutine(Later());
        if (cancelOnExit) {
            new ActionInState { Fsm = action.Fsm, StateName = action.State.Name, Coroutine = routine }.Register();
        }

        IEnumerator Later() {
            yield return new WaitForSeconds(delay.Value);

            Shake(camera, profile, action, target, range, doFreeze.Value, vibrate);
        }
    }

    /// <summary>One shake, in range of the action's target as the game's later shakes do it, if it has a range.</summary>
    private static void Shake(CameraManagerReference camera, CameraShakeProfile profile, FsmStateAction action,
        FsmOwnerDefault? target, FsmVector2? range, bool doFreeze, bool vibrate) {
        var aimed = target?.GetSafe(action);
        if (range is { IsNone: false } && aimed != null) {
            camera.DoShakeInRange(profile, action.Owner, range.Value, aimed.transform.position, doFreeze, vibrate);
        } else {
            camera.DoShake(profile, action.Owner, doFreeze, vibrate);
        }
    }

    #endregion

    #region FadeNestedFadeGroup

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroup action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the group fades as the scene host's (the action fades it with the group's
    /// own routine). Uncopied, the Phantom's Final Fog, switched on and faded in over 5 s at her last phase, stayed
    /// see-through for the friend while the host's arena filled with fog (2,561 such fades in the room dumps).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FadeNestedFadeGroup action) => action.OnEnter();

    #endregion

    #region CancelCameraShake

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, CancelCameraShake action) => true;

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, CancelCameraShake action) => action.OnEnter();

    #endregion

    #region SimulateDeath

    /// <summary>
    /// Builds network data from the FSM action (it has run: FsmActionHooks calls orig first): the corpse it made in the
    /// scene host's game, if any, as a death sends it (HealthManagerComponent.TakeHostCorpse: its place, turn and
    /// velocity), so the copy's corpse starts there (SimulatedCorpse). Its target's place would not do: the next state
    /// may move it at once (the Brood Mother's flies go to (-100, 10) in Ready for Mother: 163 units off), and the scene
    /// host's corpse is flung by the killing hit (the friend's popped 3 to 6 units off with no fling; NOTES 1083).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeath action) {
        var target = action.target.GetSafe(action);
        WriteDeathCorpse(data, target);
        WriteDeathPlace(data, target);
        return true;
    }

    /// <summary>The corpse a simulated death made in the scene host's game, if any (read by ReadDeathCorpse).</summary>
    private static void WriteDeathCorpse(EntityNetworkData data, GameObject? target) {
        byte number = 0;
        var corpse = target == null ? null : HealthManagerComponent.TakeHostCorpse(target, out number);
        data.Packet.Write(corpse != null);
        if (corpse != null) {
            var body = corpse.GetComponent<Rigidbody2D>();
            data.Packet.Write(corpse.transform.position.x);
            data.Packet.Write(corpse.transform.position.y);
            data.Packet.Write(corpse.transform.eulerAngles.z);
            data.Packet.Write(body != null ? body.linearVelocity.x : 0f);
            data.Packet.Write(body != null ? body.linearVelocity.y : 0f);
            data.Packet.Write(number); // (0.7.2) the thrown component's number for it, 0 when it is not followed
        }
    }

    private static CorpseSnapshot? ReadDeathCorpse(EntityNetworkData data) =>
        data.Packet.ReadBool()
            ? new CorpseSnapshot(new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat()), data.Packet.ReadFloat(),
                new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat()), data.Packet.ReadByte())
            : null;

    /// <summary>
    /// Applies network data to the FSM action: the copy shows the death's effects (its sound, the camera shake when it
    /// is on screen, its blood) and, as the game's action does, its corpse when that is a recyclable one (SimulatedCorpse);
    /// not the journal's kill (the save is the host's). A summoned enemy that its boss takes back dies so (the Savage
    /// Beastfly's bugs, the Brood Mother's small flies), and the Widow's and Garmond's staggers: uncopied, the friend
    /// heard no death and felt no shake (865 such actions in the room dumps, with the two below).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeath action) {
        // a start-up state's action comes with no data (EmitDeathEffects skips it); no corpse in the scene host's game,
        // none here
        var corpse = data != null ? ReadDeathCorpse(data) : null;
        var place = data != null ? ReadDeathPlace(data) : null;
        EmitDeathEffects(data, TargetOf(action.Fsm, action.target), corpse, place);
    }

    /// <summary>
    /// (coop, 0.7 hits, fix order 4(c)) The scene host's enemy's place as its SimulateDeath ran (DeathPlaces): a copy
    /// emits its effects from there. A bool, then x and y.
    /// </summary>
    private static void WriteDeathPlace(EntityNetworkData data, GameObject? target) {
        data.Packet.Write(target != null);
        if (target != null) {
            data.Packet.Write(target.transform.position.x);
            data.Packet.Write(target.transform.position.y);
        }
    }

    private static Vector2? ReadDeathPlace(EntityNetworkData data) =>
        data.Packet.ReadBool() ? new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat()) : null;

    /// <summary>The scene host's corpse as SimulateDeath made it: its place, turn (degrees), velocity and the number the
    /// copy's follows it by (0: not followed).</summary>
    private readonly record struct CorpseSnapshot(Vector2 Position, float Rotation, Vector2 Velocity, byte Number);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data,
        EnemyDeathEffectsRegular.SimulateDeathNoCorpse action) {
        WriteDeathPlace(data, action.Target.GetSafe(action));
        return true;
    }

    /// <summary>Applies network data to the FSM action: as <see cref="EnemyDeathEffectsRegular.SimulateDeath"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data,
        EnemyDeathEffectsRegular.SimulateDeathNoCorpse action) =>
        EmitDeathEffects(data, TargetOf(action.Fsm, action.Target), null, data != null ? ReadDeathPlace(data) : null);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeathV2 action) {
        var target = action.Target.GetSafe(action);
        // (coop, 0.7.3) its corpse too: a pirate its captain calls again and again leaves one of a pool at each death
        WriteDeathCorpse(data, target);
        WriteDeathPlace(data, target);
        return true;
    }

    /// <summary>Applies network data to the FSM action: as <see cref="EnemyDeathEffectsRegular.SimulateDeath"/>.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, EnemyDeathEffectsRegular.SimulateDeathV2 action) {
        var corpse = data != null ? ReadDeathCorpse(data) : null;
        EmitDeathEffects(data, TargetOf(action.Fsm, action.Target), corpse, data != null ? ReadDeathPlace(data) : null);
    }

    private static readonly System.Reflection.MethodInfo? EmitEffectsMethod = typeof(EnemyDeathEffects).GetMethod(
        "EmitEffects", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    );

    private static readonly System.Reflection.MethodInfo? EmitCorpseMethod = typeof(EnemyDeathEffects).GetMethod(
        "EmitCorpse", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
    );

    private static readonly System.Reflection.PropertyInfo? CorpseRecyclableProperty = typeof(EnemyDeathEffects)
        .GetProperty("IsCorpseRecyclable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic);

    /// <summary>
    /// The death effects of a copy (EnemyDeathEffects.EmitEffects); with the scene host's corpse, first the copy's own
    /// as SimulateDeath makes it (SimulatedCorpse).
    /// </summary>
    private static void EmitDeathEffects(EntityNetworkData? data, GameObject? target, CorpseSnapshot? corpse = null,
        Vector2? place = null) {
        // a start-up state's action comes with no data (EntityInitializer, for every copy, the scene host's too):
        // skipped, or it would play in every game
        if (data == null) {
            return;
        }

        var effects = target == null ? null : target.GetComponent<EnemyDeathEffectsRegular>();
        if (effects != null) {
            // (coop, 0.7 Sounds A, known-differences rows 245 and 246) a copy this game's own hit killed, dying by its
            // FSM's SimulateDeath on the scene host's word (the Pond Skater's Death state), leaves out the hit sounds
            // that killing hit just played here, as a regular death does (KillSounds): the friend heard
            // enemy_damage_old once more than the host at each Pond Skater it killed
            var health = target!.GetComponent<HealthManager>();
            if (health != null && SimulatedDeathSkipsRepeats()) {
                KillSounds.Seen.BeginDeath(health.GetInstanceID(), Time.unscaledTimeAsDouble);
            }

            // (coop, 0.7 hits, fix order 4(c)) from the scene host's place (DeathPlaces): its copy may have left it
            // already in this frame (the Moss Mothers' crawler, Dormant at x -100, its renderer off)
            var moved = place != null && DeathPlaces.FromHostPlace(true);
            var own = target!.transform.position;
            if (moved) target.transform.position = new Vector3(place!.Value.x, place.Value.y, own.z);

            try {
                EmitEffectsMethod?.Invoke(effects, [corpse is { } snapshot ? SimulatedCorpse(effects, snapshot) : null]);
            } finally {
                KillSounds.Seen.EndDeath();
                if (moved) target.transform.position = own;
            }
        }
    }

    /// <summary>(coop, 0.7) Whether a copied SimulateDeath leaves out its killing hit's sounds. Not inlined: its twin
    /// skips it (false), and the death plays them again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SimulatedDeathSkipsRepeats() => true;

    /// <summary>
    /// (coop, 0.6 enemies B, Task 8; NOTES 1081) A copy's corpse from SimulateDeath, as the game's action makes it in the
    /// scene host's game: only a recyclable corpse (a pooled one), with no attack direction. The Brood Mother takes her
    /// small flies back by SimulateDeath, and each one's corpse (Corpse Slab Fly BabyExploder) pops with a hit box of
    /// damage 2: without it, the late pops showed only in the game that runs the room, and the friend could not be hit
    /// by them (NOTES 972). It starts as the scene host's (snapshot), as a death's corpse does. Null when the switch is
    /// off, the corpse is not recyclable, or making it threw: the death's sounds, shake and blood still play (SSMP's
    /// apply swallows a throw, and Wisp_03's Bell Goomba lost all three in the friend's game in 5 of 5 runs; NOTES 1083),
    /// and the throw is logged with its place.
    /// </summary>
    private static GameObject? SimulatedCorpse(EnemyDeathEffects effects, CorpseSnapshot snapshot) {
        if (!CopiesSimulatedCorpse() || EmitCorpseMethod == null || CorpseRecyclableProperty?.GetValue(effects) is not true) {
            return null;
        }

        try {
            object?[] args = [null, 1f, AttackTypes.Generic, NailElements.None, null, null, false];
            var corpse = EmitCorpseMethod.Invoke(effects, args) as GameObject;
            if (corpse != null) {
                HealthManagerComponent.ApplyCorpseSnapshot(corpse, snapshot.Position, snapshot.Rotation, snapshot.Velocity);
                HealthManagerComponent.FollowHostCorpse(effects.gameObject, snapshot.Number, corpse);
            }

            return corpse;
        } catch (System.Exception e) {
            var inner = e.InnerException ?? e;
            Logger.Warn($"(coop) a copied SimulateDeath's corpse failed on {effects.name}: {inner.GetType().Name}: " +
                        $"{inner.Message} {inner.StackTrace?.Split('\n')[0].Trim()}");
            return null;
        }
    }

    /// <summary>The switch: skipped in a twin, a copy's SimulateDeath leaves no corpse, as before this fix.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CopiesSimulatedCorpse() => true;

    #endregion

    #region ScreenFlash

    /// <summary>Builds network data from the FSM action: none for this game's hero's own hit feedback (HitFeedback).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ScreenFlash action) => !OwnHitFeedback(action);

    /// <summary>Applies network data to the FSM action: the same flash on this player's screen.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ScreenFlash action) => action.OnEnter();

    #endregion

    #region ScreenFlashTrobbio

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, ScreenFlashTrobbio action) => true;

    /// <summary>Applies network data to the FSM action: Trobbio's bomb flash on this player's screen.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, ScreenFlashTrobbio action) => action.OnEnter();

    #endregion

    #region PlayRandomAudioClipTable

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTable action) =>
        WritePick(data, action.Table.Value as RandomAudioClipTable);

    /// <summary>Applies network data to the FSM action: the scene host's sound from the table (EntityFsmActions.Picks).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTable action) =>
        PlayWithPick(data, action.Table.Value as RandomAudioClipTable, action.OnEnter);

    /// <summary>Builds network data from the FSM action: the scene host's pick from the table.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTableV2 action) =>
        WritePick(data, action.Table.Value as RandomAudioClipTable);

    /// <summary>
    /// Applies network data to the FSM action: the scene host's sound from the table, as PlayRandomAudioClipTable.
    /// Uncopied, the friend heard none of Moorwing's flaps from it.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTableV2 action) =>
        PlayWithPick(data, action.Table.Value as RandomAudioClipTable, action.OnEnter);

    /// <summary>Builds network data from the FSM action: the scene host's pick from the table.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayRandomAudioClipTableV3 action) =>
        WritePick(data, action.Table.Value as RandomAudioClipTable);

    /// <summary>(coop, 0.7.1 hits) Applies network data to the FSM action, as V2: the Cogwork Dancers' roar together,
    /// the Widow's, the Coral Hunter's and the Grasshopper Slashers' played in the scene host's game alone. Not at a
    /// copy's start-up: a Ward Corpse Projectile's Dormant has its launch sound.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, PlayRandomAudioClipTableV3 action) {
        if (data != null) PlayWithPick(data, action.Table.Value as RandomAudioClipTable, action.OnEnter);
    }

    #endregion

    #region PlayAudioEvent

    /// <summary>Where the action spawns its sound in this game: its spawn position plus its spawn point's (OnEnter).</summary>
    private static Vector3 SpawnAt(PlayAudioEventBase action) {
        var point = action.spawnPoint.GetSafe(action);
        return action.spawnPosition.Value + (point != null ? point.transform.position : Vector3.zero);
    }

    /// <summary>Builds network data from the FSM action: where the scene host's game spawned the sound.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEvent action) {
        var at = SpawnAt(action);
        data.Packet.Write(at.x);
        data.Packet.Write(at.y);
        data.Packet.Write(at.z);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the sound spawns where the scene host's did, and each game's own camera
    /// decides if it is near enough to hear (AudioEventManager.TryPlayAudioClip). (0.7 sounds A) The Skull Tyrant's
    /// Rewake leap plays its landings as he comes up far away; the copy got them two frames before his move, at his old
    /// place by the friend's camera, so the friend heard landings the host's game dropped as too far.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEvent action) {
        if (data == null) {
            action.OnEnter();
            return;
        }

        var host = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var kept = action.spawnPosition.Value;
        action.spawnPosition.Value = kept + (host - SpawnAt(action));
        try {
            action.OnEnter();
        } finally {
            action.spawnPosition.Value = kept;
        }
    }

    #endregion

    #region PlayAudioEventRandomBool

    /// <summary>
    /// Builds network data from the FSM action, when the scene host's game played it (CopiedSounds.SendsRandomBool):
    /// where it spawned the sound.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEventRandomBool action) {
        if (!CopiedSounds.SendsRandomBool(action.doPlay.Value)) {
            return false;
        }

        var at = SpawnAt(action);
        data.Packet.Write(at.x);
        data.Packet.Write(at.y);
        data.Packet.Write(at.z);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the sound spawns where the scene host's did, played whatever the copy's
    /// own doPlay holds (the scene host's game played it), and each game's own camera decides if it is near enough to
    /// hear, as PlayAudioEvent's. Each game picks its own clip of the action's few (bone_worm_fall_1 to _3).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEventRandomBool action) {
        // a start-up state's action comes with no data: skipped, as PlayAudioEventRandom's
        if (data == null) {
            return;
        }

        var host = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var kept = (action.spawnPosition.Value, action.doPlay.Value);
        action.spawnPosition.Value = kept.Item1 + (host - SpawnAt(action));
        action.doPlay.Value = true;
        try {
            action.OnEnter();
        } finally {
            action.spawnPosition.Value = kept.Item1;
            action.doPlay.Value = kept.Item2;
        }
    }

    #endregion

    #region PlayAudioEventRandom

    /// <summary>
    /// Builds network data from the FSM action: Unity's random state just before the scene host's action picked its clip
    /// and pitch (they are picked inside the game's AudioEventRandom, which no other hook sees), or 2 when not known.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEventRandom action) {
        if (!CopiesPick() || _lastEventRandom.Action != action || _lastEventRandom.Frame != Time.frameCount) {
            data.Packet.Write((byte) 2);
            return true;
        }

        data.Packet.Write((byte) 1);
        data.Packet.Write(_lastEventRandom.State);
        _lastEventRandom = default;
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: its spawn picks from the scene host's random state, so the same clip and
    /// pitch (SpawnAudioEventRandom). Each game picked its own, so the friend heard another of the Last Judge's move
    /// sounds than the host at the same moment.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEventRandom action) {
        // a start-up state's action comes with no data (EntityInitializer, for every copy, the scene host's too):
        // skipped, or the sound would play in every game
        if (data == null) {
            return;
        }

        _replayEventRandom = data.Packet.ReadByte() == 1 ? (action, data.Packet.ReadString()) : default;
        try {
            action.OnEnter();
        } finally {
            _replayEventRandom = default;
        }
    }

    #endregion

    #region AudioPlayRandomVoiceFromTable

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTable action) =>
        WritePick(data, action.audioClipTable);

    /// <summary>Applies network data to the FSM action: the scene host's voice line (EntityFsmActions.Picks).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTable action) =>
        PlayWithPick(data, action.audioClipTable, () => PlayVoice(action.Fsm, action.gameObject, action.OnEnter));

    #endregion

    /// <summary>
    /// (coop, 0.7 hits) A voice ends the copied fade still running on its source, as the scene host's state ended its own:
    /// the fade's stop cut the Dock Guard Slasher's opening roar 12 to 66 ms in (4 of 4 fights at lag 50).
    /// </summary>
    private static void PlayVoice(HutongGames.PlayMaker.Fsm fsm, FsmOwnerDefault target, System.Action play) {
        var self = TargetOf(fsm, target);
        var source = self == null ? null : self.GetComponent<AudioSource>();
        if (source != null) EndFade(source);
        play();
    }

    #region AudioPlayRandomVoiceFromTableV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTableV2 action) =>
        WritePick(data, action.audioClipTable.Value as RandomAudioClipTable);

    /// <summary>Applies network data to the FSM action: the scene host's voice line (EntityFsmActions.Picks).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTableV2 action) =>
        PlayWithPick(data, action.audioClipTable.Value as RandomAudioClipTable, () => PlayVoice(action.Fsm, action.gameObject, action.OnEnter));

    #endregion

    #region AudioPlayRandomVoiceFromTableBool

    /// <summary>Builds network data from the FSM action: nothing while its bool is false, as it plays nothing then.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AudioPlayRandomVoiceFromTableBool action) =>
        action.activeBool.Value && WritePick(data, action.audioClipTable.Value as RandomAudioClipTable);

    /// <summary>
    /// (coop, 0.7.1 hits) Applies network data to the FSM action: the scene host's voice line, as V2. Its bool (Is Cogwork,
    /// Is Clover) is set by a state no copy runs, so it takes the host's, which is true or nothing was sent.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, AudioPlayRandomVoiceFromTableBool action) {
        if (data == null) return;
        action.activeBool.Value = true;
        PlayWithPick(data, action.audioClipTable.Value as RandomAudioClipTable, () => PlayVoice(action.Fsm, action.gameObject, action.OnEnter));
    }

    #endregion

    #region DoSurfaceWaterSplash

    /// <summary>
    /// (coop, 0.7 sounds B, NOTES 2747) Builds network data from the FSM action: the place of the water region the scene
    /// host's enemy splashed into (WaterSplashes), and the enemy's own: its copy stands up to 1.2 units behind it.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, DoSurfaceWaterSplash action) {
        var surface = action.SplashSurface.Value;
        var region = surface != null ? surface.GetComponentInParent<SurfaceWaterRegion>() : null;
        var splasher = action.Fsm.GetOwnerDefaultTarget(action.Splasher);
        if (region == null || splasher == null || !WaterSplashes.Copies()) {
            return false;
        }

        data.Packet.Write(region.transform.position.x);
        data.Packet.Write(region.transform.position.y);
        data.Packet.Write(splasher.transform.position.x);
        data.Packet.Write(splasher.transform.position.y);
        return true;
    }

    /// <summary>Applies network data to the FSM action: the copy's splash into this game's region at that place.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, DoSurfaceWaterSplash action) {
        // a start-up state's action comes with no data (EntityInitializer): no splash
        if (data == null) {
            return;
        }

        var x = data.Packet.ReadFloat();
        var y = data.Packet.ReadFloat();
        var from = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var splasher = action.Fsm.GetOwnerDefaultTarget(action.Splasher);
        var regions = Object.FindObjectsByType<SurfaceWaterRegion>(FindObjectsSortMode.None);
        var at = WaterSplashes.At(regions.Select(r => (r.transform.position.x, r.transform.position.y)).ToList(), x, y);
        if (splasher == null || at < 0) {
            return;
        }

        if ((DoSurfaceWaterSplash.SplashTypes) (object) action.SplashType.Value == DoSurfaceWaterSplash.SplashTypes.In) {
            var local = splasher.transform.InverseTransformPoint(
                new Vector3(from.x, from.y, splasher.transform.position.z));
            regions[at].DoSplashIn(splasher.transform, local, isBigSplash: false, playSound: true);
        } else {
            regions[at].DoSplashOut(splasher.transform, from - (Vector2) splasher.transform.position, playSound: true);
        }
    }

    #endregion

    #region SendEventToRegister

    /// <summary>
    /// Builds network data from the FSM action: a stage event (CopiedSounds.PassesRegisterEvent), a roof slam (RoofSlams)
    /// or Silk Boss's ATTACK CLEAR (SilkRubble), or a Cogwork Dancer's slam (HitPieces), or a boss's word (BossWords).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventToRegister action) =>
        CopiedSounds.PassesRegisterEvent(action.eventName.Value) || RoofSlams.Sends(action.eventName.Value) ||
        BossWords.Sends(action.eventName.Value) ||
        global::SSMP.Game.Client.Entity.Component.SilkRubble.PassesClear(action.eventName.Value) ||
        HitPieces.PassesSlam(global::GameManager.instance.sceneName, action.eventName.Value);

    /// <summary>Applies network data to the FSM action: the same event to this game's listeners.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventToRegister action) {
        EventRegister.SendEvent(action.eventName.Value);
        if (BossWords.EndOf(action.eventName.Value) is not { } word) return;

        var ended = false;
        MonoBehaviourUtil.Instance.OnUpdateEvent += Watch;
        new ActionInState { Fsm = action.Fsm, StateName = action.State.Name, ExitAction = End }.Register();

        void Watch() {
            if (CopyGone(action)) End();
        }

        void End() {
            if (ended) return;
            ended = true;
            MonoBehaviourUtil.Instance.OnUpdateEvent -= Watch;
            EventRegister.SendEvent(word);
        }
    }

    #endregion
}
