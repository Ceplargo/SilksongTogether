using System.Collections;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Random = UnityEngine.Random;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
#pragma warning disable CS0618
#pragma warning disable CS8618

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.3) The actions only Sea of Sorrow's animals use (616 room dumps): their water drops, sounds and sizes, which
/// a copy never showed. Those that only set their machine's own values (SetGameObjectDelay, the WallClinger's, IntAddV2) are
/// not copied: a copy's place, scale and clip come from the scene host.
/// A start-up state's action comes with no data (EntityInitializer, for every copy, the scene host's too): skipped.
/// </summary>
internal static partial class EntityFsmActions {
    #region FlingObjectsFromGlobalPoolTimeActive

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolTimeActive action) => true;

    /// <summary>
    /// Applies network data to the FSM action: the drops a squid or prawn throws off as it leaps out of the water, each
    /// game's own, as FlingObjectsFromGlobalPoolTime's replay.
    /// shortcut: no spawn event and no followed throw (it flings Spatter White R only): add them if it ever flings a hazard
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolTimeActive action) {
        if (data == null) return;
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Flings())
        }.Register();
        return;

        IEnumerator Flings() {
            yield return new WaitForSeconds(action.startDelay.Value);
            while (action.gameObject.Value != null && !CopyGone(action)) {
                yield return new WaitForSeconds(action.frequency.Value);
                if (CopyGone(action)) yield break;
                if (!action.active.Value) continue;
                var point = action.spawnPoint.Value;
                var from = (point != null ? point.transform.position : Vector3.zero) +
                           (action.position.IsNone ? Vector3.zero : action.position.Value);
                for (var n = Random.Range(action.spawnMin.Value, action.spawnMax.Value + 1); n > 0; n--) {
                    var (dx, dy) = (action.originVariationX?.Value ?? 0f, action.originVariationY?.Value ?? 0f);
                    var drop = action.gameObject.Value.Spawn(
                        from + new Vector3(Random.Range(-dx, dx), Random.Range(-dy, dy)), Quaternion.identity);
                    if (!drop.TryGetComponent<Rigidbody2D>(out var body)) continue;
                    var angle = Random.Range(action.angleMin.Value, action.angleMax.Value) * Mathf.Deg2Rad;
                    body.linearVelocity = Random.Range(action.speedMin.Value, action.speedMax.Value) *
                                          new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
            }
        }
    }

    #endregion

    #region LoopAudioClipInState

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, LoopAudioClipInState action) => true;

    /// <summary>Applies network data to the FSM action: a feeding prawn's slurp, looped until its state ends.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, LoopAudioClipInState action) {
        var source = data == null ? null : TargetOf(action.Fsm, action.gameObject)?.GetComponent<AudioSource>();
        if (source == null) return;
        EndFade(source);
        source.clip = action.audioClip.Value as AudioClip;
        source.loop = true;
        source.Play();
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => {
                if (source == null) return;
                source.Stop();
                source.loop = false;
            }
        }.Register();
    }

    #endregion

    #region PlayAudioEventV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEventV2 action) => true;

    /// <summary>Applies network data to the FSM action: the sound, which ends with the state if the action says so.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEventV2 action) {
        if (data == null) return;
        action.OnEnter();
        new ActionInState { Fsm = action.Fsm, StateName = action.State.Name, ExitAction = action.OnExit }.Register();
    }

    #endregion

    #region PlayAudioEventDelayed

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, PlayAudioEventDelayed action) => true;

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, PlayAudioEventDelayed action) {
        if (data != null) action.OnEnter();
    }

    #endregion

    #region AudioStopV3

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AudioStopV3 action) => true;

    /// <summary>
    /// Applies network data to the FSM action: a dying wind clam's own sound stops.
    /// shortcut: at once, not over its 0.1 s; fade as AudioStopV2's if an enemy ever uses a longer one
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AudioStopV3 action) {
        var source = data == null ? null : TargetOf(action.Fsm, action.gameObject)?.GetComponent<AudioSource>();
        if (source == null) return;
        EndFade(source);
        source.Stop();
    }

    #endregion

    #region SetBoxColliderConfig

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetBoxColliderConfig action) => true;

    /// <summary>
    /// Applies network data to the FSM action: a wind clam's box, wide and low while it is open, tall while it is shut. The
    /// copy's stayed shut, up to 1.7 units off (Bay_Island_Clam, 2026-12-25). At start-up too: the box its Init sets.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetBoxColliderConfig action) =>
        action.OnEnter();

    #endregion

    #region AddHP

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AddHP action) => action.healToMax.Value;

    /// <summary>
    /// Applies network data to the FSM action: an enemy its own script brings back to life (a clam that grows back, a
    /// tiny jelly's or a gull's next flight) can be hurt here again. Its copy had died by the game's own Die, and a dead
    /// one takes no hit. Only that: its health comes with the scene host's.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AddHP action) {
        if (data == null || !CopyRevives()) return;
        var health = TargetOf(action.Fsm, action.target)?.GetComponent<HealthManager>();
        if (health != null) health.isDead = false;
    }

    /// <summary>Not inlined: clam_regrows' twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CopyRevives() => true;

    #endregion

    #region CreateNoise

    /// <summary>
    /// Builds network data from the FSM action.
    /// shortcut: the gulls' only; drop the name test if another enemy's noise ever has to be heard in both games
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, CreateNoise action) =>
        GullNoiseCopied() && action.Fsm.GameObject.name.StartsWith("Bay Gull");

    /// <summary>
    /// Applies network data to the FSM action: the noise a gull makes as it wakes or calls, which each game's own caged
    /// gulls answer with a cry (Bay_Fort_12). Beside a copy they stayed silent.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, CreateNoise action) {
        if (data != null) action.OnEnter();
    }

    /// <summary>Not inlined: the caged gulls' twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool GullNoiseCopied() => true;

    #endregion

    #region SetScaleTemp

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetScaleTemp action) => true;

    /// <summary>Applies network data to the FSM action: the size of a Woodtock's peck, given back as its effect is pooled.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetScaleTemp action) {
        if (data != null) action.OnEnter();
    }

    #endregion

    #region AnimateScaleTo

    /// <summary>Builds network data from the FSM action: none; an enemy's own scale is the scene host's already.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, AnimateScaleTo action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.Target);
        return target != null && target != action.Fsm.GameObject && !IsObjectInRegistry(target);
    }

    /// <summary>
    /// Applies network data to the FSM action: a wind clam's head grows back over 0.5 s (its Regrow sets half its size
    /// first; its Land, the next state, sets it to full).
    /// shortcut: AnimateColor beside it is not copied, so the copy's head keeps the scene host's first colour for that 0.5 s
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, AnimateScaleTo action) {
        var target = data == null ? null : TargetOf(action.Fsm, action.Target);
        if (target == null) return;
        var (start, end) = (target.transform.localScale, action.ToLocalScale.Value);
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Grow())
        }.Register();
        return;

        IEnumerator Grow() {
            for (var t = 0f; target != null; t += Time.deltaTime) {
                var done = ScaleTween.Progress(t, action.delay.Value, action.time.Value,
                    ScaleTween.Curve(action.easeType.ToString()));
                target.transform.localScale = Vector3.Lerp(start, end, done);
                if (done >= 1f) yield break;
                yield return null;
            }
        }
    }

    #endregion
}
