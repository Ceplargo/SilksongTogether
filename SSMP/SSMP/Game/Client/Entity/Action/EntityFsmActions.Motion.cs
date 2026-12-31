using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Fsm;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
#pragma warning disable CS0618
#pragma warning disable CS8600
#pragma warning disable CS8618

namespace SSMP.Game.Client.Entity.Action;

internal static partial class EntityFsmActions {
    #region SetScale

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null || gameObject == action.Fsm.GameObject) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            return false;
        }

        var scale = action.vector.IsNone ? gameObject.transform.localScale : action.vector.Value;
        if (!action.x.IsNone) {
            scale.x = action.x.Value;
        }

        if (!action.y.IsNone) {
            scale.y = action.y.Value;
        }

        if (!action.z.IsNone) {
            scale.z = action.z.Value;
        }

        data.Packet.Write(scale.x);
        data.Packet.Write(scale.y);
        data.Packet.Write(scale.z);

        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action. (coop) One that sets the scale every frame is set again each frame its
    /// variables have moved on the copy (the scene host's FSM floats reach it: an eased Sickle Scale), until the state
    /// ends (ScaleFollow).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        Vector3? sent = data == null
            ? null
            : new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );
        if (gameObject == null) {
            return;
        }

        var scale = sent ?? Read();

        gameObject.transform.localScale = scale;

        if (!action.everyFrame || !ScaleFollow.Follows()) {
            return;
        }

        var last = Read();
        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();

        return;

        // only when moved, so a variable no replay moves never writes over the scale the scene host sent
        void Follow() {
            if (gameObject == null) {
                // its object gone mid-state (a death, the room left): the state's end may never come here
                MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow;
                return;
            }

            var now = Read();
            if (!ScaleFollow.Changed(last.x, now.x) && !ScaleFollow.Changed(last.y, now.y) &&
                !ScaleFollow.Changed(last.z, now.z)) {
                return;
            }

            last = now;
            gameObject.transform.localScale = now;
        }

        // As the action does it
        Vector3 Read() {
            var read = action.vector.IsNone ? gameObject.transform.localScale : action.vector.Value;

            if (!action.x.IsNone) {
                read.x = action.x.Value;
            }

            if (!action.y.IsNone) {
                read.y = action.y.Value;
            }

            if (!action.z.IsNone) {
                read.z = action.z.Value;
            }

            return read;
        }
    }

    #endregion

    #region SetVelocity2d

#pragma warning disable CS0618 // Type or member is obsolete

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetVelocity2d action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            //Logger.Debug("Tried getting SetVelocity2d network data, but entity is in registry");
            return false;
        }

        var rigidbody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return false;
        }

        var vector = action.vector.IsNone ? rigidbody.velocity : action.vector.Value;
        if (!action.x.IsNone) {
            vector.x = action.x.Value;
        }

        if (!action.y.IsNone) {
            vector.y = action.y.Value;
        }

        data.Packet.Write(vector.x);
        data.Packet.Write(vector.y);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetVelocity2d action) {
        var vector = new Vector2(
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat()
        );

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var rigidbody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return;
        }

        rigidbody.velocity = vector;
    }

    #endregion

    #region SetPosition

    /// <summary>(coop, 0.7.1 hits) <see cref="CopyLandings.LeavesPlace"/> for this object.</summary>
    private static bool LeavesPlace(GameObject target) => CopyLandings.LeavesPlace(target.scene.name,
        target.GetComponent<SSMP.Fsm.PredictiveInterpolation>() != null);

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPosition action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        Vector3 vector3;
        if (!action.vector.IsNone) {
            vector3 = action.vector.Value;
        } else {
            vector3 = action.space == Space.World ? gameObject.transform.position : gameObject.transform.localPosition;
        }

        if (!action.x.IsNone) {
            vector3.x = action.x.Value;
        }

        if (!action.y.IsNone) {
            vector3.y = action.y.Value;
        }

        if (!action.z.IsNone) {
            vector3.z = action.z.Value;
        }

        // (coop, 0.7.2) PlacedTargets.AsWorld
        if (PlacedTargets.AsWorld(action.space == Space.Self, gameObject == action.Fsm.GameObject,
                Entity.CopyOf(gameObject) is not null) && gameObject.transform.parent != null) {
            vector3 = gameObject.transform.parent.TransformPoint(vector3);
        }

        data.Packet.Write(vector3.x);
        data.Packet.Write(vector3.y);
        data.Packet.Write(vector3.z);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPosition action) {
        Vector3 vector3;

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);

        if (data == null) {
            if (gameObject == null) {
                return;
            }

            if (!action.vector.IsNone) {
                vector3 = action.vector.Value;
            } else {
                vector3 = action.space == Space.World
                    ? gameObject.transform.position
                    : gameObject.transform.localPosition;
            }

            if (!action.x.IsNone) {
                vector3.x = action.x.Value;
            }

            if (!action.y.IsNone) {
                vector3.y = action.y.Value;
            }

            if (!action.z.IsNone) {
                vector3.z = action.z.Value;
            }
        } else {
            vector3 = new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );

            if (gameObject == null || LeavesPlace(gameObject)) {
                return;
            }
        }

        // (coop, 0.7.2) PlacedTargets.AsWorld, as the scene host's game sent it
        if (action.space == Space.World || data != null && PlacedTargets.AsWorld(true,
                gameObject == action.Fsm.GameObject, Entity.OriginalOf(gameObject) is not null)) {
            gameObject.transform.position = vector3;
            if (action.space == Space.Self && PlacedTargets.KeepsWorldPlace() &&
                gameObject.GetComponent<PredictiveInterpolation>() is { } smoother) {
                smoother.SetNewState(vector3, isTeleport: true);
            }
        } else {
            gameObject.transform.localPosition = vector3;
        }
    }

    #endregion

    #region SetPositionToObject

    /// <summary>Builds network data from the FSM action: where the object ended up (the game has run it already).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPositionToObject action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        var position = gameObject.transform.position;
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(position.z);

        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the object goes where the scene host's went, or without data (a start-up
    /// state) to its target as the action puts it. One that follows its target every frame follows the copy's target
    /// until the state ends.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPositionToObject action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (data == null) {
            Follow();
        } else {
            var position = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());
            if (gameObject != null && !LeavesPlace(gameObject)) {
                gameObject.transform.position = position;
            }
        }

        if (!action.everyFrame || gameObject == null) {
            return;
        }

        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();

        // As the action does it
        void Follow() {
            if (gameObject == null || action.targetObject.IsNone || action.targetObject.Value == null) {
                return;
            }

            var position = action.targetObject.Value.transform.position;
            if (!action.xOffset.IsNone) {
                position.x += action.xOffset.Value;
            }

            if (!action.yOffset.IsNone) {
                position.y += action.yOffset.Value;
            }

            if (!action.zOffset.IsNone) {
                position.z += action.zOffset.Value;
            }

            if (action.overrideZ != null && !action.overrideZ.IsNone) {
                position.z = action.overrideZ.Value;
            }

            gameObject.transform.position = position;
        }
    }

    #endregion

    #region SetPositionToObject2D

    /// <summary>
    /// Builds network data from the FSM action: where the object ended up (the game has run it already). Not for an
    /// enemy, whose place SSMP sends anyway.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPositionToObject2D action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null || IsObjectInRegistry(gameObject)) {
            return false;
        }

        var position = gameObject.transform.position;
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the object goes where the scene host's went (keeping its own z), or
    /// without data (a start-up state) to its target as the action puts it. The Dock Guard Slasher puts the room's
    /// Projectile in his hand before he throws it; uncopied, the friend's game threw it from wherever it had stopped, up
    /// to 24 units off. One that follows its target every frame follows the copy's target until the state ends.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPositionToObject2D action) {
        var gameObject = TargetOf(action.Fsm, action.gameObject);
        if (data == null) {
            Follow();
        } else {
            var x = data.Packet.ReadFloat();
            var y = data.Packet.ReadFloat();
            if (gameObject != null && PlacedTargets.OnOwnTarget(!action.targetObject.IsNone &&
                    action.targetObject.Value != null && gameObject != action.targetObject.Value &&
                    gameObject.transform.IsChildOf(action.targetObject.Value.transform))) {
                Follow();
            } else if (gameObject != null) {
                gameObject.transform.position = new Vector3(x, y, gameObject.transform.position.z);
            }
        }

        if (!action.everyFrame || gameObject == null) {
            return;
        }

        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();

        // As the action does it
        void Follow() {
            if (gameObject == null || action.targetObject.IsNone || action.targetObject.Value == null) {
                return;
            }

            var target = action.targetObject.Value.transform.position;
            gameObject.transform.position = new Vector3(
                target.x + (action.xOffset.IsNone ? 0f : action.xOffset.Value),
                target.y + (action.yOffset.IsNone ? 0f : action.yOffset.Value),
                gameObject.transform.position.z
            );
        }
    }

    #endregion

    #region SetPosition2d

    /// <summary>
    /// (coop, 0.6 enemies A) Builds network data from the FSM action: where the object ended up (the game has run it
    /// already), when PlacedTargets sends it (Lost Lace's Slam Tendrils).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPosition2d action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null || !PlacedTargets.Sends(action.everyFrame, IsHero(gameObject), IsObjectInRegistry(gameObject))) {
            return false;
        }

        var position = gameObject.transform.position;
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        return true;
    }

    /// <summary>
    /// (coop, 0.6 enemies A) Applies network data to the FSM action: the object goes where the scene host's went,
    /// keeping its own z. Without data (a start-up state) nothing moves, as before: the copy's variables are not the
    /// scene host's.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPosition2d action) {
        if (data == null) {
            return;
        }

        var x = data.Packet.ReadFloat();
        var y = data.Packet.ReadFloat();
        var gameObject = TargetOf(action.Fsm, action.gameObject);
        if (gameObject != null && !IsHero(gameObject)) {
            gameObject.transform.position = new Vector3(x, y, gameObject.transform.position.z);
        }
    }

    /// <summary>Whether the object is this game's hero.</summary>
    private static bool IsHero(GameObject gameObject) =>
        global::HeroController.SilentInstance is { } hero && hero.gameObject == gameObject;

    #endregion

    #region MatchScaleSign

    /// <summary>
    /// Builds network data from the FSM action: the scale its target ended up with. Not for the FSM's own object or an
    /// enemy, whose facing SSMP sends anyway.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, MatchScaleSign action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return false;
        }

        var scale = target.transform.localScale;
        data.Packet.Write(scale.x);
        data.Packet.Write(scale.y);
        return true;
    }

    /// <summary>
    /// Applies network data to the FSM action: the target faces as the scene host's (the Slasher's Projectile flies the
    /// way it faces), or without data (a start-up state) matches its object's facing as the action does.
    /// shortcut: an EveryFrame match is applied once, at the state's start; follow it each frame if a boss needs that.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, MatchScaleSign action) {
        var target = TargetOf(action.Fsm, action.Target);
        Vector3 scale;
        if (data != null) {
            scale = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), 0f);
        } else if (target != null && action.MatchTo.Value != null) {
            var own = target.transform.lossyScale;
            var to = action.MatchTo.Value.transform.lossyScale;
            scale = target.transform.localScale;
            if (own.x * to.x < 0f) scale.x = -scale.x;
            if (own.y * to.y < 0f) scale.y = -scale.y;
        } else {
            return;
        }

        if (target != null) {
            target.transform.localScale = new Vector3(scale.x, scale.y, target.transform.localScale.z);
        }
    }

    #endregion

    #region MatchScaleSignV2

    /// <summary>
    /// (coop, 0.6 enemies A) Builds network data from the FSM action: the scale its target ended up with, as for
    /// MatchScaleSign. Not for the FSM's own object or an entity. A Black Thread Core's whip sign (in every dumped room
    /// the only use).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, MatchScaleSignV2 action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.Target);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) {
            return false;
        }

        var scale = target.transform.localScale;
        data.Packet.Write(scale.x);
        data.Packet.Write(scale.y);
        return true;
    }

    /// <summary>
    /// (coop, 0.6 enemies A) Applies network data to the FSM action: the target's scale as the scene host's, or without
    /// data (a copy's init, TakeoverStates.SetsCoreWhipSign) the action's own rule: per axis, MatchScaleSign gives the
    /// target its object's world sign, InvertScaleSign the opposite one.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, MatchScaleSignV2 action) {
        var target = TargetOf(action.Fsm, action.Target);
        var matchTo = TargetOf(action.Fsm, action.MatchTo);
        Vector3 scale;
        if (data != null) {
            scale = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), 0f);
        } else if (target != null && matchTo != null) {
            var own = target.transform.lossyScale;
            var to = matchTo.transform.lossyScale;
            scale = target.transform.localScale;
            scale.x = Matched(scale.x, own.x, to.x, action.MatchX);
            scale.y = Matched(scale.y, own.y, to.y, action.MatchY);
        } else {
            return;
        }

        if (target != null) {
            target.transform.localScale = new Vector3(scale.x, scale.y, target.transform.localScale.z);
        }

        static float Matched(float local, float own, float to, HutongGames.PlayMaker.FsmEnum match) {
            var type = (MatchScaleSignV2.MatchType) (object) match.Value;
            if (type == MatchScaleSignV2.MatchType.None) return local;
            if (type == MatchScaleSignV2.MatchType.InvertScaleSign) own = -own;
            return own * to < 0f ? -local : local;
        }
    }

    #endregion

    #region RandomlyFlipScale

    /// <summary>
    /// (coop, 0.6 enemies B) Builds network data from the FSM action: the x scale its object ended up with (this runs
    /// after its OnEnter), so the other games take the scene host's random flip (FlipFollow). Not for the FSM's own
    /// object or an entity, whose scale SSMP sends. The Clover Dancers' Tornado_Spin.
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, HutongGames.PlayMaker.Actions.RandomlyFlipScale action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target) || !FlipFollow.Takes()) {
            return false;
        }

        data.Packet.Write(target.transform.localScale.x);
        return true;
    }

    /// <summary>
    /// (coop, 0.6 enemies B) Applies network data to the FSM action: the object's x scale takes the scene host's sign.
    /// Without data (a copy's init) nothing: a copy flips no coin of its own.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, HutongGames.PlayMaker.Actions.RandomlyFlipScale action) {
        if (data == null) {
            return;
        }

        var sent = data.Packet.ReadFloat();
        var target = TargetOf(action.Fsm, action.gameObject);
        if (target == null) {
            return;
        }

        var scale = target.transform.localScale;
        target.transform.localScale = new Vector3(FlipFollow.Took(scale.x, sent), scale.y, scale.z);
    }

    #endregion

    #region SetRotation

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetRotation action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        // (coop) an entity that turns by its RotationComponent sends its own turn too, in its state's order (OwnTurn)
        var turnsByComponent = EntityRegistry.TryGetEntry(gameObject, out var entry) &&
                               System.Array.IndexOf(entry.ComponentTypes ?? [], Component.EntityComponentType.Rotation) >= 0;
        if (!OwnTurn.Replays(IsObjectInRegistry(gameObject), turnsByComponent)) {
            //Logger.Debug("Tried getting SetPosition network data, but entity is in registry");
            return false;
        }

        Vector3 vector3;
        if (action.quaternion.IsNone) {
            if (action.vector.IsNone) {
                vector3 = action.space == Space.Self
                    ? gameObject.transform.localEulerAngles
                    : gameObject.transform.eulerAngles;
            } else {
                vector3 = action.vector.Value;
            }
        } else {
            vector3 = action.quaternion.Value.eulerAngles;
        }

        if (!action.xAngle.IsNone) {
            vector3.x = action.xAngle.Value;
        }

        if (!action.yAngle.IsNone) {
            vector3.y = action.yAngle.Value;
        }

        if (!action.zAngle.IsNone) {
            vector3.z = action.zAngle.Value;
        }

        data.Packet.Write(vector3.x);
        data.Packet.Write(vector3.y);
        data.Packet.Write(vector3.z);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetRotation action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);

        Vector3 euler;
        if (data == null) {
            // Host path: read current state from the FSM action.
            if (gameObject == null) return;

            if (!action.quaternion.IsNone) {
                euler = action.quaternion.Value.eulerAngles;
            } else if (!action.vector.IsNone) {
                euler = action.vector.Value;
            } else {
                euler = action.space == Space.Self
                    ? gameObject.transform.localEulerAngles
                    : gameObject.transform.eulerAngles;
            }

            if (!action.xAngle.IsNone) euler.x = action.xAngle.Value;
            if (!action.yAngle.IsNone) euler.y = action.yAngle.Value;
            if (!action.zAngle.IsNone) euler.z = action.zAngle.Value;
        } else {
            // Client path: always consume packet bytes to keep the stream in sync,
            // even if the target object is gone.
            euler = new Vector3(
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat(),
                data.Packet.ReadFloat()
            );

            if (gameObject == null) return;
        }

        if (action.space == Space.Self) {
            gameObject.transform.localEulerAngles = euler;
        } else {
            gameObject.transform.eulerAngles = euler;
        }
    }

    #endregion

    #region SetBoxCollider2DSizeVector

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetBoxCollider2DSizeVector action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetBoxCollider2DSizeVector action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject1);
        if (gameObject == null) {
            return;
        }

        var collider = gameObject.GetComponent<BoxCollider2D>();
        if (collider == null) {
            return;
        }

        if (!action.size.IsNone) {
            collider.size = action.size.Value;
        }

        if (!action.offset.IsNone) {
            collider.offset = action.offset.Value;
        }
    }

    #endregion

    #region FlingObject

    /// <summary>
    /// (coop, 0.7 sounds B, NOTES 2747) Builds network data from the FSM action: the speed the scene host's random throw
    /// gave what its state created or took off its parent (CreatedFlings), and the place it was thrown from: a copy's
    /// pin and mask hung 1 to 2 units off the scene host's, and landed up to 2.5 apart (0.7 looks, NOTES 2783).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FlingObject action) {
        var flung = action.flungObject.OwnerOption == OwnerDefaultOption.UseOwner
            ? null
            : action.flungObject.GameObject;
        if (!CreatedFlings.Sends(flung?.Name,
                action.State.Actions.OfType<CreateObject>().Select(create => create.storeObject?.Name),
                action.State.Actions.OfType<SetParent>().Where(free => free.parent?.Value == null)
                    .Select(free => free.gameObject?.GameObject?.Name))) {
            return false;
        }

        var rigidbody = flung!.Value != null ? flung.Value.GetComponent<Rigidbody2D>() : null;
        if (rigidbody == null) {
            return false;
        }

        data.Packet.Write(rigidbody.linearVelocity.x);
        data.Packet.Write(rigidbody.linearVelocity.y);
        data.Packet.Write(flung.Value.transform.position.x);
        data.Packet.Write(flung.Value.transform.position.y);
        return true;
    }

    /// <summary>Applies network data to the FSM action: the scene host's throw on this game's copy of the object.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FlingObject action) {
        // a start-up state's action comes with no data (EntityInitializer): no throw
        if (data == null) {
            return;
        }

        var velocity = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var place = new Vector2(data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var flung = action.Fsm.GetOwnerDefaultTarget(action.flungObject);
        var rigidbody = flung != null ? flung.GetComponent<Rigidbody2D>() : null;
        if (rigidbody != null) {
            flung!.transform.position = new Vector3(place.x, place.y, flung.transform.position.z);
            rigidbody.linearVelocity = velocity;
        }
    }

    #endregion

    #region SetVelocityAsAngle

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetVelocityAsAngle action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            //Logger.Debug("Tried getting SetVelocityAsAngle network data, but entity is in registry");
            return false;
        }

        data.Packet.Write(action.speed.Value);
        data.Packet.Write(action.angle.Value);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetVelocityAsAngle action) {
        var speed = data.Packet.ReadFloat();
        var angle = data.Packet.ReadFloat();

        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var rigidbody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return;
        }

        var x = speed * Mathf.Cos(angle * ((float) System.Math.PI / 180f));
        var y = speed * Mathf.Sin(angle * ((float) System.Math.PI / 180f));

        rigidbody.velocity = new Vector2(x, y);
    }

    #endregion

    #region iTweenMoveBy

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, iTweenMoveBy action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        return !IsObjectInRegistry(gameObject);
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, iTweenMoveBy action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var id = action.itweenID;

        var args = new Hashtable {
            { "amount", action.vector.IsNone ? Vector3.zero : action.vector.Value }, {
                action.speed.IsNone ? "time" : "speed",
                (float) (action.speed.IsNone
                    ? (action.time.IsNone ? 1.0 : action.time.Value)
                    : (double) action.speed.Value)
            },
            { "delay", (float) (action.delay.IsNone ? 0.0 : (double) action.delay.Value) },
            { "easetype", action.easeType },
            { "looptype", action.loopType },
            { "oncomplete", "iTweenOnComplete" },
            { "oncompleteparams", id },
            { "onstart", "iTweenOnStart" },
            { "onstartparams", id },
            { "ignoretimescale", !action.realTime.IsNone && action.realTime.Value },
            { "space", action.space },
            { "name", action.id.IsNone ? "" : (object) action.id.Value }, {
                "axis",
                action.axis == iTweenFsmAction.AxisRestriction.none
                    ? ""
                    : Enum.GetName(typeof(iTweenFsmAction.AxisRestriction), action.axis) ?? ""
            }
        };

        if (!action.orientToPath.IsNone) {
            args.Add("orienttopath", action.orientToPath.Value);
        }

        if (!action.lookAtObject.IsNone) {
            args.Add(
                "looktarget",
                action.lookAtVector.IsNone
                    ? action.lookAtObject.Value.transform.position
                    : action.lookAtObject.Value.transform.position + action.lookAtVector.Value
            );
        } else if (!action.lookAtVector.IsNone) {
            args.Add("looktarget", action.lookAtVector.Value);
        }

        if (!action.lookAtObject.IsNone || !action.lookAtVector.IsNone) {
            args.Add("looktime", (float) (action.lookTime.IsNone ? 0.0 : (double) action.lookTime.Value));
        }

        action.itweenType = "move";

        iTween.MoveBy(gameObject, args);
    }

    #endregion

    #region ScaleTo

    private static bool GetNetworkDataFromAction(EntityNetworkData data, ScaleTo action) {
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null || target == action.Fsm.GameObject || IsObjectInRegistry(target)) return false;
        data.Packet.Write(action.target.Value.x);
        data.Packet.Write(action.target.Value.y);
        data.Packet.Write(action.target.Value.z);
        data.Packet.Write(action.duration.Value);
        data.Packet.Write(action.delay.Value);
        data.Packet.Write((byte) action.curve);
        return true;
    }

    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, ScaleTo action) {
        var end = data == null ? action.target.Value
            : new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var duration = data?.Packet.ReadFloat() ?? action.duration.Value;
        var delay = data?.Packet.ReadFloat() ?? action.delay.Value;
        var curve = data == null ? (int) action.curve : data.Packet.ReadByte();
        var target = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (target == null || !ScaleTween.ReplaysScaleTo()) return;
        var start = target.transform.localScale;
        var elapsed = 0f;
        MonoBehaviourUtil.Instance.OnUpdateEvent += Follow;
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            ExitAction = () => MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow
        }.Register();
        Follow();
        return;

        // The disabled copy's FSM never runs ScaleTo.OnUpdate; stop its replay with the source state.
        void Follow() {
            if (target == null) {
                MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow;
                return;
            }
            elapsed += Time.deltaTime;
            target.transform.localScale = Vector3.Lerp(start, end, ScaleTween.Progress(elapsed, delay, duration, curve));
            if (elapsed >= delay + duration) MonoBehaviourUtil.Instance.OnUpdateEvent -= Follow;
        }
    }

    #endregion

    #region iTweenScaleTo

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, iTweenScaleTo action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            return false;
        }

        return action.loopType == iTween.LoopType.none;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, iTweenScaleTo action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var vector = action.vectorScale.IsNone ? Vector3.zero : action.vectorScale.Value;

        if (!action.transformScale.IsNone && action.transformScale.Value) {
            vector = action.transformScale.Value.transform.localScale + vector;
        }

        var id = action.itweenID;

        iTween.ScaleTo(
            gameObject, iTween.Hash(
                "scale",
                vector,
                "name",
                action.id.IsNone ? "" : action.id.Value,
                action.speed.IsNone ? "time" : "speed",
                (float) (action.speed.IsNone
                    ? action.time.IsNone ? 1.0 : action.time.Value
                    : (double) action.speed.Value),
                "delay",
                (float) (action.delay.IsNone ? 0.0 : (double) action.delay.Value),
                "easetype",
                action.easeType,
                "looptype",
                action.loopType,
                "oncomplete",
                "iTweenOnComplete",
                "oncompleteparams",
                id,
                "onstart",
                "iTweenOnStart",
                "onstartparams",
                id,
                "ignoretimescale",
                (action.realTime.IsNone ? 0 : action.realTime.Value ? 1 : 0) > 0
            )
        );
    }

    #endregion

    #region SetGravity2dScale

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetGravity2dScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        return !IsObjectInRegistry(gameObject);
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetGravity2dScale action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var rigidBody = gameObject.GetComponent<Rigidbody2D>();
        if (rigidBody == null) {
            return;
        }

        rigidBody.gravityScale = action.gravityScale.Value;
    }

    #endregion

    #region SetCollider

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return false;
        }

        if (IsObjectInRegistry(gameObject)) {
            //Logger.Debug("Tried getting SetCollider network data, but entity is in registry");
            return false;
        }

        data.Packet.Write(action.active.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var collider = gameObject.GetComponent<Collider2D>();
        if (collider == null) {
            return;
        }

        SwitchCollider(action, collider, data == null ? action.active.Value : data.Packet.ReadBool(), action.resetOnExit);
    }

    /// <summary>(coop, 0.7.4) Switches a late copy's boxes as the state it learns has them (LateBoxes).</summary>
    internal static void TakeLateBoxes(HutongGames.PlayMaker.Fsm fsm, string stateName, bool learnedBefore) {
        foreach (var action in fsm.GetState(stateName)?.Actions ?? []) {
            if (action is not SetCollider { Enabled: true } box) continue;
            var target = fsm.GetOwnerDefaultTarget(box.gameObject);
            if (target == null || !LateBoxes.Takes(learnedBefore, IsObjectInRegistry(target)) ||
                !target.TryGetComponent<Collider2D>(out var collider)) continue;
            // print only (the proof runs read it)
            Logger.Info($"(coop) late box {fsm.GameObject.name}/{target.name} by {fsm.Name}/{stateName}: " +
                        $"{collider.enabled} -> {box.active.Value}");
            SwitchCollider(box, collider, box.active.Value, box.resetOnExit);
        }
    }

    /// <summary>(coop, 0.7 looks) Colliders whose reset waits for a physics step (ColliderResets.Waits).</summary>
    private static readonly Dictionary<Collider2D, Coroutine> WaitingResets = [];

    /// <summary>(coop, 0.7 looks) Switches a copy's collider, and as the action does when its state ends, puts it back once
    /// the scene host's FSM leaves the state, or before a later state's switch of the same object (ColliderResets,
    /// LaterSwitches).</summary>
    private static void SwitchCollider(FsmStateAction action, Collider2D collider, bool active, bool resetOnExit) {
        RunEarlyResets(action.Fsm, action.State.Name, collider.gameObject);
        if (WaitingResets.TryGetValue(collider, out var waiting)) {
            if (!active && !resetOnExit) return;  // it is going off already, after its physics step
            MonoBehaviourUtil.Instance.StopCoroutine(waiting);
            WaitingResets.Remove(collider);
        }

        collider.enabled = active;
        if (ColliderResets.OnExit(resetOnExit, active, IsObjectInRegistry(collider.gameObject)) is not { } back) {
            return;
        }

        var onAt = Time.fixedTime;
        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Target = collider.gameObject,
            ExitAction = () => {
                if (collider == null) return;
                if (ColliderResets.Waits(back, onAt, Time.fixedTime)) {
                    WaitingResets[collider] = MonoBehaviourUtil.Instance.StartCoroutine(ResetAfterStep());
                } else {
                    collider.enabled = back;
                }
            }
        }.Register();
        return;

        IEnumerator ResetAfterStep() {
            while (ColliderResets.Waits(back, onAt, Time.fixedTime)) yield return null;
            WaitingResets.Remove(collider);
            if (collider != null) collider.enabled = back;
        }
    }

    #endregion

    #region SetCircleCollider

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetCircleCollider action) {
        if (action.gameObject == null) {
            return false;
        }

        data.Packet.Write(action.active.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetCircleCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var collider = gameObject.GetComponent<CircleCollider2D>();
        if (collider != null) {
            collider.enabled = data == null ? action.active.Value : data.Packet.ReadBool();
        }
    }

    #endregion

    #region SetPolygonCollider

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetPolygonCollider action) {
        if (action.gameObject == null) {
            return false;
        }

        data.Packet.Write(action.active.Value);
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData? data, SetPolygonCollider action) {
        var gameObject = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (gameObject == null) {
            return;
        }

        var collider = gameObject.GetComponent<PolygonCollider2D>();
        if (collider != null) {
            SwitchCollider(action, collider, data == null ? action.active.Value : data.Packet.ReadBool(), action.resetOnExit);
        }
    }

    #endregion

    #region MoveLiftChain

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, MoveLiftChain action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, MoveLiftChain action) {
        var go = action.target.GetSafe(action);
        if (go == null) {
            return;
        }

        var liftChain = go.GetComponent<LiftChain>();
        if (liftChain == null) {
            return;
        }

        action.Apply(liftChain);
    }

    #endregion

    #region StopLiftChain

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, StopLiftChain action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, StopLiftChain action) {
        var go = action.target.GetSafe(action);
        if (go == null) {
            return;
        }

        var liftChain = go.GetComponent<LiftChain>();
        if (liftChain == null) {
            return;
        }

        action.Apply(liftChain);
    }

    #endregion

    #region SetIsKinematic2d

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SetIsKinematic2d action) =>
        !CopiesStayKinematic(action.Fsm.GetOwnerDefaultTarget(action.gameObject));

    /// <summary>
    /// The other players' copy of an enemy is moved by SSMP and stays kinematic, so a switch on the enemy itself is
    /// not copied: a copied switch to dynamic gave the Dock Guard Slasher's copy gravity, and on the friend's screen it
    /// fell through the floor between SSMP's updates (half the samples more than 3 units off, up to 67 below).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool CopiesStayKinematic(GameObject? gameObject) => gameObject != null && IsObjectInRegistry(gameObject);

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SetIsKinematic2d action) {
        var go = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (go == null) {
            return;
        }

        var rigidbody = go.GetComponent<Rigidbody2D>();
        if (rigidbody == null) {
            return;
        }

        rigidbody.isKinematic = action.isKinematic.Value;
    }

    #endregion
}
