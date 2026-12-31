using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
#pragma warning disable CS0618
#pragma warning disable CS8600
#pragma warning disable CS8618

namespace SSMP.Game.Client.Entity.Action;

internal static partial class EntityFsmActions {
    #region SetFsmBool

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmBool action) {
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == action.Fsm.GameObject) {
            return false;
        }

        var setValue = action.setValue.Value;
        data.Packet.Write(setValue);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmBool action) {
        var setValue = data.Packet.ReadBool();

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmBool = fsm.FsmVariables.FindFsmBool(action.variableName.Value);

        fsmBool?.Value = setValue;
    }

    #endregion

    #region SetFsmInt

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmInt action) {
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == action.Fsm.GameObject) {
            return false;
        }

        var setValue = action.setValue.Value;
        data.Packet.Write(setValue);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmInt action) {
        var setValue = data.Packet.ReadInt();

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmInt = fsm.FsmVariables.GetFsmInt(action.variableName.Value);

        fsmInt?.Value = setValue;
    }

    #endregion

    #region SetFsmFloat

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmFloat action) {
        // TODO: if action.setValue can be a reference, make sure to network it
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return gameObject != action.Fsm.GameObject;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmFloat action) {
        if (action.setValue == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmFloat = fsm.FsmVariables.GetFsmFloat(action.variableName.Value);

        fsmFloat?.Value = action.setValue.Value;
    }

    #endregion

    #region SetFsmString

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetFsmString action) {
        // TODO: if action.setValue can be a reference, make sure to network it
        if (action.setValue == null) {
            return false;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        return gameObject != action.Fsm.GameObject;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetFsmString action) {
        if (action.setValue == null) {
            return;
        }

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var fsm = ActionHelpers.GetGameObjectFsm(gameObject, action.fsmName.Value);
        if (fsm == null) {
            return;
        }

        var fsmString = fsm.FsmVariables.GetFsmString(action.variableName.Value);
        if (fsmString == null) {
            return;
        }

        fsmString.Value = action.setValue.Value;
    }

    #endregion

    #region SendEventByName

    /// <summary>
    /// Builds network data from the FSM action: (coop, 0.7 looks) a seed when it starts one of Silk Boss's Rubble Fields,
    /// so every game's field drops its boulders alike (0 for any other target).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventByName action) {
        if (action.eventTarget.gameObject.GameObject.Value == action.Fsm.GameObject.gameObject) {
            return false;
        }

        // (coop, 0.7.1 World) a room's sound gate that dropped this event in this game: not sent (RoomGates)
        if (GateDropped(EventTargetOf(action.Fsm, action.eventTarget))) {
            return false;
        }

        data.Packet.Write(global::SSMP.Game.Client.Entity.Component.SilkRubble.Sent(
            EventTargetOf(action.Fsm, action.eventTarget)
        ));
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventByName action) {
        var seed = data.Packet.ReadInt();
        global::SSMP.Game.Client.Entity.Component.SilkRubble.Received(EventTargetOf(action.Fsm, action.eventTarget), seed);
        if (action.delay.Value < 1.0 / 1000.0) {
            SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
        } else {
            // We need to delay the event sending ourselves, because the FSM that we are executing in is not enabled
            // The usual implementation of SendEventByName will thus not work
            MonoBehaviourUtil.Instance.StartCoroutine(DelayEvent());

            IEnumerator DelayEvent() {
                yield return new WaitForSeconds(action.delay.Value);

                SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
            }
        }
    }

    /// <summary>
    /// Send a copied FSM event. The copy is made before its original's start-up has run, so an FSM variable that
    /// start-up fills with a scene object (the Dock Guard Slasher's "Boss Scene", where it sends LAVA START and its
    /// calls for minions and the Thrower) is empty on the copy: such a target is taken from the original's FSM, so the
    /// other players' arena moves on with the scene host's.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static void SendCopiedEvent(HutongGames.PlayMaker.Fsm fsm, FsmEventTarget eventTarget, string eventName) {
        // (coop, 0.7.4) as the game's own, an event that waits out its delay ends with its enemy
        if (fsm.GameObject == null) return;

        if (eventTarget.target is FsmEventTarget.EventTarget.GameObject or FsmEventTarget.EventTarget.GameObjectFSM &&
            eventTarget.gameObject != null &&
            TargetOf(fsm, eventTarget.gameObject) is { } target &&
            !global::SSMP.Game.Client.Entity.Component.SongGolemRocks.Sends(target.transform.parent?.name, target.name)) {
            return; // (0.7 looks) the Fourth Chorus's rock stages: the follow carries the rocks
        }

        OpenGate(EventTargetOf(fsm, eventTarget));
        fsm.Event(eventTarget, eventName);
    }

    /// <summary>(coop, 0.7.1 World) A room's sound gate (RoomGates) on the event's target, or null.</summary>
    private static PlayMakerFSM? GateOf(GameObject? target) =>
        target == null ? null : target.GetComponents<PlayMakerFSM>().FirstOrDefault(f => RoomGates.Gated(target.name, f.FsmName));

    private static readonly HarmonyLib.AccessTools.FieldRef<Wait, float> GateWaited =
        HarmonyLib.AccessTools.FieldRefAccess<Wait, float>("timer");

    /// <summary>The gate that took an event this frame, and the frame.</summary>
    private static (PlayMakerFSM? Gate, int Frame) _gateTook;

    /// <summary>
    /// (coop, 0.7.1 World) The scene host's game, its action's event just sent: whether the room's sound gate it went to
    /// dropped it (RoomGates.Dropped); one it took is noted for the frame.
    /// </summary>
    private static bool GateDropped(GameObject? target) {
        if (GateOf(target) is not { } gate || !RoomGates.Filters()) return false;
        var wait = gate.Fsm.ActiveState?.Actions.OfType<Wait>().FirstOrDefault();
        if (RoomGates.Dropped(gate.ActiveStateName, wait != null ? GateWaited(wait) : 0f,
                _gateTook.Gate == gate && _gateTook.Frame == Time.frameCount)) {
            return true;
        }

        _gateTook = (gate, Time.frameCount);
        return false;
    }

    /// <summary>(coop, 0.7.1 World) Another game: the scene host's gate took the event that comes, so this game's takes it
    /// too, out of its wait if it still waits (RoomGates).</summary>
    private static void OpenGate(GameObject? target) {
        if (GateOf(target) is { } gate && gate.ActiveStateName != RoomGates.Open) {
            gate.SetState(RoomGates.Open);
        }
    }

    /// <summary>The object an event aims at when its target is an object (else null).</summary>
    private static GameObject? EventTargetOf(HutongGames.PlayMaker.Fsm fsm, FsmEventTarget eventTarget) =>
        eventTarget.target is FsmEventTarget.EventTarget.GameObject or FsmEventTarget.EventTarget.GameObjectFSM &&
        eventTarget.gameObject != null
            ? TargetOf(fsm, eventTarget.gameObject)
            : null;

    /// <summary>
    /// The object a copy's action aims at. A variable that is empty on the copy is filled from the original's FSM
    /// first (the copy is made before the original's start-up fills such variables with scene objects).
    /// </summary>
    private static GameObject? TargetOf(HutongGames.PlayMaker.Fsm fsm, FsmOwnerDefault target) =>
        target.OwnerOption == OwnerDefaultOption.UseOwner ? fsm.GameObject : TargetOf(fsm, target.GameObject);

    /// <summary>The object a copy's object variable holds, filled from the original's FSM as above.</summary>
    private static GameObject? TargetOf(HutongGames.PlayMaker.Fsm fsm, FsmGameObject? variable) {
        if (variable is { UseVariable: true, Value: null } &&
            Entity.OriginalOf(fsm.GameObject) is { } original &&
            original.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == fsm.Name) is { } originalFsm &&
            originalFsm.FsmVariables.FindFsmGameObject(variable.Name)?.Value is { } found) {
            variable.Value = found;
        }

        return variable?.Value;
    }

    #endregion

    #region SendEventByNameV2

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventByNameV2 action) {
        return action.eventTarget.gameObject.GameObject.Value != action.Fsm.GameObject.gameObject;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventByNameV2 action) {
        if (action.delay.Value < 1.0 / 1000.0) {
            SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
        } else {
            // We need to delay the event sending ourselves, because the FSM that we are executing in is not enabled
            // The usual implementation of SendEventByNameV2 will thus not work
            MonoBehaviourUtil.Instance.StartCoroutine(DelayEvent());

            IEnumerator DelayEvent() {
                yield return new WaitForSeconds(action.delay.Value);

                SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
            }
        }
    }

    #endregion

    #region SendEventByNameV3

    /// <summary>Builds network data from the FSM action: only when it sent its event (GatedEvents), as SendEventByNameV2.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendEventByNameV3 action) {
        return GatedEvents.Sends(action.activeBool.Value, action.activeBool.IsNone) &&
               action.eventTarget.gameObject.GameObject.Value != action.Fsm.GameObject.gameObject;
    }

    /// <summary>Applies network data to the FSM action. The scene host's game checked its active bool; a copy's
    /// initialization run (no data) checks the copy's own, as the game's OnEnter would.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendEventByNameV3 action) {
        if (data == null && !GatedEvents.Sends(action.activeBool.Value, action.activeBool.IsNone)) {
            return;
        }

        if (action.delay.Value < 1.0 / 1000.0) {
            SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
        } else {
            // The FSM that we are executing in is not enabled, so the delay is ours (as SendEventByNameV2's)
            MonoBehaviourUtil.Instance.StartCoroutine(DelayEvent());

            IEnumerator DelayEvent() {
                yield return new WaitForSeconds(action.delay.Value);

                SendCopiedEvent(action.Fsm, action.eventTarget, action.sendEvent.Value);
            }
        }
    }

    #endregion

    #region SendHealthManagerDeathEvent

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SendHealthManagerDeathEvent action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SendHealthManagerDeathEvent action) {
        var gameObject = action.target.OwnerOption == OwnerDefaultOption.UseOwner
            ? action.Owner
            : action.target.GameObject.Value;

        if (gameObject == null) {
            return;
        }

        var healthManager = gameObject.GetComponent<HealthManager>();
        if (healthManager == null) {
            return;
        }

        healthManager.SendDeathEvent();
    }

    #endregion
}
