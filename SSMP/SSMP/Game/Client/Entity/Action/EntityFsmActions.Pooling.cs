using System.Collections;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Random = UnityEngine.Random;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local
#pragma warning disable CS0618
#pragma warning disable CS8600
#pragma warning disable CS8618

namespace SSMP.Game.Client.Entity.Action;

internal static partial class EntityFsmActions {
    #region SpawnObjectFromGlobalPool

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPool action) {
        // (coop, 0.7.4) no prefab, so the game spawned nothing (Lost Lace's CS Summon): looking up what it spawned threw here
        // and cut off the rest of the state, her 0.25 s wait before she vanishes
        if (!action.gameObject.Value) return false;

        // We first check whether this action results in the spawning of an entity that is managed by the
        // system. Because if so, it would already be handled by an EntitySpawn packet instead, and this will only
        // duplicate the spawning and leave it uncontrolled. So we don't send the data at all
        if (EntitySpawnEvent.Invoke(
                new EntitySpawnDetails {
                    Type = EntitySpawnType.FsmAction,
                    Action = action,
                    GameObject = action.storeObject.Value
                }
            )) {
            //Logger.Debug($"Tried getting SpawnObjectFromGlobalPool network data, but spawned object is entity");
            return false;
        }

        if (action.storeObject.Value is { } spawned) PlainSpawns.Add(spawned.GetInstanceID());

        var position = Vector3.zero;
        var euler = Vector3.up;

        var spawnPoint = action.spawnPoint.Value;
        if (spawnPoint != null) {
            position = spawnPoint.transform.position;
            if (!action.position.IsNone) {
                position += action.position.Value;
            }

            euler = !action.rotation.IsNone ? action.rotation.Value : spawnPoint.transform.eulerAngles;
        } else {
            if (!action.position.IsNone)
                position = action.position.Value;
            if (!action.rotation.IsNone)
                euler = action.rotation.Value;
        }

        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(position.z);

        data.Packet.Write(euler.x);
        data.Packet.Write(euler.y);
        data.Packet.Write(euler.z);

        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPool action) {
        var position = new Vector3(
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat()
        );
        var euler = new Vector3(
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat()
        );

        if (action.gameObject?.Value == null) {
            return;
        }

        // (coop) the scene host's spawned ones show here instead (the Last Judge's charge bombs)
        if (SSMP.Game.Client.Entity.Component.ThrownComponent.SuppressesFlung(action.Fsm.GameObject, action.gameObject.Value)) {
            return;
        }

        // (coop) a silk this copy already showed (LateSilk: its state came before this spawn) is not spawned again
        if (action.gameObject.Value.GetComponent<SilkPossession>() != null && action.storeObject.Value is { } shown
            && shown.activeInHierarchy && shown.GetComponent<SilkPossession>() != null) {
            return;
        }

        var spawnedObject = action.gameObject.Value.Spawn(position, Quaternion.Euler(euler));
        ThreadsThrow(action.Fsm.GameObject, spawnedObject);
        action.storeObject.Value = spawnedObject;
    }

    #endregion

    #region FlingObjectsFromGlobalPool

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPool action) {
        // We first check whether the game object belonging to the Rigidbody2D in the action is an object that is
        // managed by the system. Because if so, it means that we have already caught its spawning in the IL hook
        // for the action and sent an EntitySpawn packet instead. So we need not also network this action separately.
        var rigidbody = action.rb2d;
        if (rigidbody != null && rigidbody.gameObject != null && IsFlungEntity(rigidbody.gameObject)) {
            //Logger.Debug(
            //    "Skipping getting network data for FlingObjectsFromGlobalPool, because spawned objects are managed by
            // system"
            //);
            return false;
        }

        var position = Vector3.zero;

        var spawnPoint = action.spawnPoint.Value;
        if (spawnPoint != null) {
            position = spawnPoint.transform.position;
            if (!action.position.IsNone) {
                position += action.position.Value;
            }
        } else if (!action.position.IsNone) {
            position = action.position.Value;
        }

        if (!RandomActionValues.TryGetValue(action, out var queue)) {
            return false;
        }

        if (queue.Count == 0) {
            //Logger.Debug("Getting data for FlingObjectsFromGlobalPool has not enough items in queue 1");
            return false;
        }

        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(position.z);

        var numSpawns = (int) queue.Dequeue();
        data.Packet.Write((byte) numSpawns);
        // (coop, 0.7.4) each one's number, so the other games' copies follow this game's (ThrownRule)
        foreach (var number in SSMP.Game.Client.Entity.Component.ThrownComponent.NumbersFlung(action, numSpawns)) data.Packet.Write(number);

        for (var i = 0; i < numSpawns; i++) {
            if (action.originVariationX != null) {
                if (queue.Count == 0) {
                    //Logger.Debug("Getting data for FlingObjectsFromGlobalPool has not enough items in queue 2");
                    return false;
                }

                var originVariationX = (float) queue.Dequeue();
                data.Packet.Write(originVariationX);
            } else {
                data.Packet.Write(0f);
            }

            if (action.originVariationY != null) {
                if (queue.Count == 0) {
                    //Logger.Debug("Getting data for FlingObjectsFromGlobalPool has not enough items in queue 3");
                    return false;
                }

                var originVariationY = (float) queue.Dequeue();
                data.Packet.Write(originVariationY);
            } else {
                data.Packet.Write(0f);
            }

            if (queue.Count < 2) {
                //Logger.Debug("Getting data for FlingObjectsFromGlobalPool has not enough items in queue 4");
                queue.Clear();
                return false;
            }

            var speed = (float) queue.Dequeue();
            var angle = (float) queue.Dequeue();

            data.Packet.Write(speed);
            data.Packet.Write(angle);
        }

        queue.Clear();
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPool action) {
        if (!action.gameObject.Value) return; // (coop, 0.7.4) no prefab here: nothing to spawn
        var position = new Vector3(
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat()
        );

        var numSpawns = data.Packet.ReadByte();
        var numbers = new byte[numSpawns];
        for (var i = 0; i < numSpawns; i++) numbers[i] = data.Packet.ReadByte();
        for (var i = 0; i < numSpawns; i++) {
            var go = action.gameObject.Value.Spawn(position, Quaternion.Euler(Vector3.zero));
            // (coop, 0.6) a followed fling's replayed object goes back to the pool: the scene host's copy shows here
            SSMP.Game.Client.Entity.Component.ThrownComponent.Flung(action.Fsm?.GameObject, go);

            var originVariationX = data.Packet.ReadFloat();
            position.x += originVariationX;

            var originVariationY = data.Packet.ReadFloat();
            position.y += originVariationY;

            go.transform.position = position;

            ThreadsThrow(action.Fsm?.GameObject, go);

            var speed = data.Packet.ReadFloat();
            var angle = data.Packet.ReadFloat();

            var x = speed * Mathf.Cos(angle * ((float) System.Math.PI / 180f));
            var y = speed * Mathf.Sin(angle * ((float) System.Math.PI / 180f));

            var rigidBody = go.GetComponent<Rigidbody2D>();
            if (rigidBody == null) {
                return;
            }

            if (!go.activeSelf) continue; // put back by Flung; its values are read all the same
            rigidBody.velocity = new Vector2(x, y);

            if (!action.FSM.IsNone) {
                FSMUtility.LocateFSM(go, action.FSM.Value).SendEvent(action.FSMEvent.Value);
            }

            SSMP.Game.Client.Entity.Component.ThrownComponent.FollowsFling(action.Fsm?.GameObject, numbers[i], go);
        }
    }

    #endregion

    #region SpawnRandomObjectsRadialV2

    /// <summary>
    /// (coop) Builds network data from the FSM action: the scene host's spawn point, its count and each object's
    /// angle error (stored by its IL hook as its OnEnter ran). The Crystal Drifter's Crystal Burst spikes come this way,
    /// and the other games had none: no hurting spikes around a copy that burst (PEAK's enemy sweep rows, Peak_02's 72 of
    /// 72 damagers).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SpawnRandomObjectsRadialV2 action) {
        if (!RandomActionValues.TryGetValue(action, out var queue)) return false;
        var point = action.SpawnPoint.GetSafe(action);
        if (!CopiesRadialSpawns() || point == null || action.Prefab.Value == null || IsEnemyPrefab(action.Prefab.Value) ||
            queue.Count == 0) {
            queue.Clear();
            return false;
        }

        var count = (int) queue.Dequeue();
        if (queue.Count < count) {
            queue.Clear();
            return false;
        }

        var position = point.transform.position;
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(position.z);
        data.Packet.Write((byte) count);
        for (var i = 0; i < count; i++) data.Packet.Write((float) queue.Dequeue());
        queue.Clear();
        return true;
    }

    /// <summary>(coop) Applies network data to the FSM action: the same objects at the same angles round the scene
    /// host's spawn point, as its OnEnter puts them (parented to the copy's spawn point where it parents them).</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SpawnRandomObjectsRadialV2 action) {
        var position = new Vector3(data.Packet.ReadFloat(), data.Packet.ReadFloat(), data.Packet.ReadFloat());
        var count = data.Packet.ReadByte();
        var errors = new float[count];
        for (var i = 0; i < count; i++) errors[i] = data.Packet.ReadFloat();
        var prefab = action.Prefab.Value;
        var point = action.SpawnPoint.GetSafe(action);
        if (prefab == null || CopyGone(action)) return;
        for (var i = 0; i < count; i++) {
            var spawned = prefab.Spawn(action.SpawnAsChildren.Value && point != null ? point.transform : null);
            var angle = Mathf.Lerp(action.MinAngle.Value, action.MaxAngle.Value, (float) i / count) + errors[i];
            spawned.transform.SetRotation2D(angle);
            var rad = angle * ((float) System.Math.PI / 180f);
            spawned.transform.position = position + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) *
                action.SpawnRadius.Value;
            SSMP.Game.Client.Entity.Component.ThrownComponent.Burst(action.Fsm?.GameObject, spawned); // (0.7.4) ThrownRule
        }
    }

    /// <summary>(coop) Whether the scene host's SpawnRandomObjectsRadialV2 goes to the other games.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // its check's twin switches it off with a patch
    private static bool CopiesRadialSpawns() => true;

    #endregion

    #region FlingObjectsFromGlobalPoolVel

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolVel action) {
        // We first check whether the game object belonging to the Rigidbody2D in the action is an object that is
        // managed by the system. Because if so, it means that we have already caught its spawning in the IL hook
        // for the action and sent an EntitySpawn packet instead. So we need not also network this action separately.
        var rigidbody = action.rb2d;
        if (rigidbody != null && rigidbody.gameObject != null && IsFlungEntity(rigidbody.gameObject)) {
            //Logger.Debug(
            //    "Skipping getting network data for FlingObjectsFromGlobalPool, because spawned objects are managed by
            // system"
            //);
            return false;
        }

        var position = Vector3.zero;

        var spawnPoint = action.spawnPoint.Value;
        if (spawnPoint != null) {
            position = spawnPoint.transform.position;
            if (!action.position.IsNone) {
                position += action.position.Value;
            }
        } else if (!action.position.IsNone) {
            position = action.position.Value;
        }

        if (!RandomActionValues.TryGetValue(action, out var queue)) {
            return false;
        }

        if (queue.Count == 0) {
            //Logger.Debug("Getting data for FlingObjectsFromGlobalPoolVel has not enough items in queue 1");
            return false;
        }

        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        data.Packet.Write(position.z);

        var numSpawns = (int) queue.Dequeue();
        data.Packet.Write((byte) numSpawns);

        for (var i = 0; i < numSpawns; i++) {
            if (action.originVariationX != null) {
                if (queue.Count == 0) {
                    //Logger.Debug("Getting data for FlingObjectsFromGlobalPoolVel has not enough items in queue 2");
                    return false;
                }

                var originVariationX = (float) queue.Dequeue();
                data.Packet.Write(originVariationX);
            } else {
                data.Packet.Write(0f);
            }

            if (action.originVariationY != null) {
                if (queue.Count == 0) {
                    //Logger.Debug("Getting data for FlingObjectsFromGlobalPoolVel has not enough items in queue 3");
                    return false;
                }

                var originVariationY = (float) queue.Dequeue();
                data.Packet.Write(originVariationY);
            } else {
                data.Packet.Write(0f);
            }

            if (queue.Count < 2) {
                //Logger.Debug("Getting data for FlingObjectsFromGlobalPoolVel has not enough items in queue 4");
                queue.Clear();
                return false;
            }

            var speedX = (float) queue.Dequeue();
            var speedY = (float) queue.Dequeue();

            data.Packet.Write(speedX);
            data.Packet.Write(speedY);
        }

        queue.Clear();
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolVel action) {
        if (!action.gameObject.Value) return; // (coop, 0.7.4) no prefab here: nothing to spawn
        var position = new Vector3(
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat(),
            data.Packet.ReadFloat()
        );

        var numSpawns = data.Packet.ReadByte();
        for (var i = 0; i < numSpawns; i++) {
            var go = action.gameObject.Value.Spawn(position, Quaternion.Euler(Vector3.zero));
            // (coop, 0.6) a followed fling's replayed object goes back to the pool: the scene host's copy shows here
            SSMP.Game.Client.Entity.Component.ThrownComponent.Flung(action.Fsm?.GameObject, go);

            var originVariationX = data.Packet.ReadFloat();
            position.x += originVariationX;

            var originVariationY = data.Packet.ReadFloat();
            position.y += originVariationY;

            go.transform.position = position;

            ThreadsThrow(action.Fsm?.GameObject, go);

            var speedX = data.Packet.ReadFloat();
            var speedY = data.Packet.ReadFloat();

            var rigidBody = go.GetComponent<Rigidbody2D>();
            if (rigidBody == null) {
                return;
            }

            if (!go.activeSelf) continue; // put back by Flung; its values are read all the same
            rigidBody.velocity = new Vector2(speedX, speedY);
        }
    }

    #endregion

    #region FlingObjectsFromGlobalPoolTime

    /// <summary>Builds network data from the FSM action.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolTime action) {
        return true;
    }

    /// <summary>Applies network data to the FSM action.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolTime action) {
        // (coop, 0.6 enemies B) the scene host's flung ones show here instead (FlungThrows: the Bell Eater's shots, each
        // game's own 6 to 9 units apart after 1 s; NOTES 1244)
        if (SSMP.Game.Client.Entity.Component.ThrownComponent.SuppressesFlung(action.Fsm.GameObject, action.gameObject.Value)) {
            return;
        }

        var coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Behaviour());

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = coroutine
        }.Register();
        return;

        IEnumerator Behaviour() {
            while (true) {
                yield return new WaitForSeconds(action.frequency.Value);

                // (coop) its copy gone, as the other over-time replays: a copy hidden mid-replay with the friend still in
                // the room kept flinging (fling_gone: the Giant Centipede's Spit Roof, 59 shots in 3 s)
                if (action.gameObject.Value == null || EndsGoneFlings() && CopyGone(action)) {
                    break;
                }

                var position = Vector3.zero;

                var spawnPoint = action.spawnPoint.Value;
                if (spawnPoint != null) {
                    position = spawnPoint.transform.position;
                    if (!action.position.IsNone) {
                        position += action.position.Value;
                    }
                } else if (!action.position.IsNone) {
                    position = action.position.Value;
                }

                var numSpawns = Random.Range(action.spawnMin.Value, action.spawnMax.Value + 1);
                for (var i = 0; i < numSpawns; i++) {
                    var gameObject = action.gameObject.Value.Spawn(position, Quaternion.Euler(Vector3.zero));

                    if (action.originVariationX != null) {
                        position.x += Random.Range(-action.originVariationX.Value, action.originVariationX.Value);
                    }

                    if (action.originVariationY != null) {
                        position.y += Random.Range(-action.originVariationY.Value, action.originVariationY.Value);
                    }

                    gameObject.transform.position = position;
                    ThreadsThrow(action.Fsm.GameObject, gameObject);

                    var rigidBody = gameObject.GetComponent<Rigidbody2D>();
                    if (rigidBody == null) {
                        continue;
                    }

                    var speed = Random.Range(action.speedMin.Value, action.speedMax.Value);
                    var angle = Random.Range(action.angleMin.Value, action.angleMax.Value);

                    var x = speed * Mathf.Cos(angle * ((float) System.Math.PI / 180f));
                    var y = speed * Mathf.Sin(angle * ((float) System.Math.PI / 180f));

                    rigidBody.velocity = new Vector2(x, y);
                }
            }
        }
    }

    #endregion

    #region FlingObjectsFromGlobalPoolVelTime

    /// <summary>Builds network data from the FSM action: none; the copy flings at its own times, as the Time one.</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolVelTime action) =>
        FlingVelTime.Copies();

    /// <summary>
    /// (coop, 0.4) Applies network data to the FSM action: flings as FlingObjectsFromGlobalPoolTime's replay, each
    /// velocity from its x and y speed ranges (FlingVelTime).
    /// shortcut: no spawn event for its flung objects (the Time one's OnUpdate hook): add one if it ever flings an entity
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, FlingObjectsFromGlobalPoolVelTime action) {
        // (coop, 0.6 world A) the scene host's flung ones show here instead (FlungThrows: Plasmified Zango's Lifeblood
        // Projectiles, each game's own 19.1 units apart after 1 s; NOTES 1260)
        if (SSMP.Game.Client.Entity.Component.ThrownComponent.SuppressesFlung(action.Fsm.GameObject, action.gameObject.Value)) {
            return;
        }

        var coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Behaviour());

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = coroutine
        }.Register();
        return;

        IEnumerator Behaviour() {
            while (true) {
                yield return new WaitForSeconds(action.frequency.Value);

                if (action.gameObject.Value == null || EndsGoneFlings() && CopyGone(action)) {
                    break;
                }

                var position = Vector3.zero;
                var spawnPoint = action.spawnPoint.Value;
                if (spawnPoint != null) {
                    position = spawnPoint.transform.position;
                    if (!action.position.IsNone) {
                        position += action.position.Value;
                    }
                } else if (!action.position.IsNone) {
                    position = action.position.Value;
                }

                var numSpawns = Random.Range(action.spawnMin.Value, action.spawnMax.Value + 1);
                for (var i = 0; i < numSpawns; i++) {
                    var gameObject = action.gameObject.Value.Spawn(position, Quaternion.Euler(Vector3.zero));

                    if (action.originVariationX != null) {
                        position.x += Random.Range(-action.originVariationX.Value, action.originVariationX.Value);
                    }

                    if (action.originVariationY != null) {
                        position.y += Random.Range(-action.originVariationY.Value, action.originVariationY.Value);
                    }

                    gameObject.transform.position = position;
                    ThreadsThrow(action.Fsm.GameObject, gameObject);

                    var rigidBody = gameObject.GetComponent<Rigidbody2D>();
                    if (rigidBody == null) {
                        continue;
                    }

                    var (x, y) = FlingVelTime.Velocity(action.speedMinX.Value, action.speedMaxX.Value,
                        action.speedMinY.Value, action.speedMaxY.Value, Random.Range);
                    rigidBody.velocity = new Vector2(x, y);
                }
            }
        }
    }

    #endregion

    #region SpawnObjectFromGlobalPoolDelay

    /// <summary>
    /// Builds network data from the FSM action: the scene host's random delay (set in its OnEnter, which runs before
    /// this). The Widow's falling slashes come this way, and the other players never saw them (24 of 45 of her attacks).
    /// </summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPoolDelay action) {
        if (action.gameObject.Value == null || IsEnemyPrefab(action.gameObject.Value)) {
            return false;
        }

        if (_delayMade != action && DelaySpawns.SentWhenMade(action.Fsm.GameObject?.scene.name)) return false;

        data.Packet.Write((float) AccessTools.Field(typeof(SpawnObjectFromGlobalPoolDelay), "timer").GetValue(action));
        return true;
    }

    /// <summary>(coop, 0.7.1 hits) The delayed spawn made just now (TellDelayMade).</summary>
    private static SpawnObjectFromGlobalPoolDelay? _delayMade;

    /// <summary>(coop, 0.7.1 hits) A delayed spawn made, told as the action's entry is (DelaySpawns.SentWhenMade).</summary>
    private static void TellDelayMade(SpawnObjectFromGlobalPoolDelay self) {
        if (!DelaySpawns.SentWhenMade(self.Fsm?.GameObject?.scene.name)) return;
        _delayMade = self;
        try {
            FsmActionHooks.Tell(self);
        } finally {
            _delayMade = null;
        }
    }

    /// <summary>Applies network data to the FSM action: the same object after the same delay, where the copy's spawn
    /// point is then, unless the scene host's FSM left the state first; one due as it is left is made then (DelaySpawns).
    /// One whose state was left in the same update is made after its delay all the same (StaleStates.RunsOut).
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPoolDelay action) {
        var delay = data.Packet.ReadFloat();
        var began = Time.time;
        var realBegan = Time.realtimeSinceStartup;  // (coop, 0.6) DelaySpawns.Elapsed
        var made = false;
        var coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Behaviour());

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = coroutine,
            ExitAction = () => {
                if (DelaySpawns.AtExit(made, DelaySpawns.Elapsed(Time.time - began, Time.realtimeSinceStartup - realBegan),
                        delay)) Spawn();
            },
            DelayedSpawns = true
        }.Register();
        return;

        IEnumerator Behaviour() {
            yield return new WaitForSeconds(delay);
            Spawn();
        }

        void Spawn() {
            made = true;
            if (action.gameObject.Value != null && !CopyGone(action)) {
                var (position, euler) = PoolSpawnPlace(action.spawnPoint.Value, action.position, action.rotation, Vector3.zero);
                var spawned = action.gameObject.Value.Spawn();
                spawned.transform.position = position;
                spawned.transform.eulerAngles = euler;
                action.storeObject.Value = spawned;
                ThreadsThrow(action.Fsm.GameObject, spawned);
            }
        }
    }

    #endregion

    #region SpawnObjectFromGlobalPoolOverTime

    /// <summary>Builds network data from the FSM action. The Last Judge's charge drops its bombs this way, and the
    /// other players never saw them (8 of her 68 attacks).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPoolOverTime action) {
        if (action.gameObject.Value == null || IsEnemyPrefab(action.gameObject.Value) ||
            !OverTimeSpawns.Sends(_dropping == action)) return false;

        var (position, _) = PoolSpawnPlace(action.spawnPoint.Value, action.position, action.rotation, Vector3.up);
        data.Packet.Write(position.x);
        data.Packet.Write(position.y);
        return true;
    }

    /// <summary>(coop, 0.7.1 hits) The over-time spawn that dropped an object just now (TellDrop).</summary>
    private static SpawnObjectFromGlobalPoolOverTime? _dropping;

    /// <summary>(coop, 0.7.1 hits) An over-time spawn's drop, told as the action's entry is (OverTimeSpawns).</summary>
    private static void TellDrop(SpawnObjectFromGlobalPoolOverTime action) {
        _dropping = action;
        try {
            FsmActionHooks.Tell(action);
        } finally {
            _dropping = null;
        }
    }

    /// <summary>Applies network data to the FSM action: the object the scene host's just dropped, where it dropped it.
    /// </summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPoolOverTime action) {
        var hosts = (data.Packet.ReadFloat(), data.Packet.ReadFloat());
        // (coop) the scene host's spawned ones show here instead, each where and when the host's was (its charge bombs)
        if (SSMP.Game.Client.Entity.Component.ThrownComponent.SuppressesFlung(action.Fsm.GameObject, action.gameObject.Value)) {
            return;
        }

        if (OverTimeSpawns.SendsEach()) {
            Spawn();
            return;
        }

        var coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Behaviour());

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = coroutine
        }.Register();
        return;

        IEnumerator Behaviour() {
            while (action.frequency.Value > 0) {
                yield return new WaitForSeconds(action.frequency.Value);
                if (!Spawn()) break;
            }
        }

        bool Spawn() {
            if (action.gameObject.Value == null || CopyGone(action)) return false;
            var (position, euler) = PoolSpawnPlace(action.spawnPoint.Value, action.position, action.rotation, Vector3.up);
            (position.x, position.y) = OverTimeSpawns.Place(hosts, (position.x, position.y));
            ThreadsThrow(action.Fsm.GameObject, action.gameObject.Value.Spawn(position, Quaternion.Euler(euler)));
            return true;
        }
    }

    #endregion

    #region SpawnObjectFromGlobalPoolOverTimeV2

    /// <summary>
    /// (coop) Whether the scene host's over-time spawns of the second kind are copied (a check's twin switches it off
    /// with a patch).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CopiesOverTimeV2() => true;

    /// <summary>Builds network data from the FSM action. The Rock Roller's trail of Delayed Pop Explosions comes this way
    /// while it rolls or flies, and the other players saw 2 or 3 of its 30 to 50 pops (0.3.21 Task 12, NOTES 367).</summary>
    private static bool GetNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPoolOverTimeV2 action) =>
        CopiesOverTimeV2() && action.gameObject.Value != null && !IsEnemyPrefab(action.gameObject.Value);

    /// <summary>Applies network data to the FSM action: the same object every period while the scene host's FSM stays
    /// in the state, where the copy's spawn point is then, moved and scaled at random within the action's ranges as
    /// the game's own spawn is.</summary>
    private static void ApplyNetworkDataFromAction(EntityNetworkData data, SpawnObjectFromGlobalPoolOverTimeV2 action) {
        var coroutine = MonoBehaviourUtil.Instance.StartCoroutine(Behaviour());

        new ActionInState {
            Fsm = action.Fsm,
            StateName = action.State.Name,
            Coroutine = coroutine
        }.Register();
        return;

        IEnumerator Behaviour() {
            while (action.frequency.Value > 0) {
                yield return new WaitForSeconds(action.frequency.Value);

                if (action.gameObject.Value == null || CopyGone(action)) {
                    break;
                }

                var (position, euler) = PoolSpawnPlace(action.spawnPoint.Value, action.position, action.rotation, Vector3.up);
                var spawned = action.gameObject.Value.Spawn(position, Quaternion.Euler(euler));
                if (action.originVariationX != null) {
                    spawned.transform.Translate(Random.Range(-action.originVariationX.Value, action.originVariationX.Value), 0f, 0f, Space.World);
                }

                if (action.originVariationY != null) {
                    spawned.transform.Translate(0f, Random.Range(-action.originVariationY.Value, action.originVariationY.Value), 0f, Space.World);
                }

                if (action.scaleMin != null && action.scaleMax != null) {
                    var scale = Random.Range(action.scaleMin.Value, action.scaleMax.Value);
                    if (Mathf.Abs(scale - 1f) > 0.001f) {
                        spawned.transform.localScale = new Vector3(scale, scale, scale);
                    }
                }

                ThreadsThrow(action.Fsm.GameObject, spawned);
            }
        }
    }

    #endregion

    /// <summary>
    /// (0.7.4) What a Black Thread enemy throws here is as in the scene host's game: black, and a hit of 2 masks. The game's
    /// own spawn actions do it as they run (BlackThreadState.HandleDamagerSpawn); a replay doesn't run them. The game undoes it
    /// as the thing goes back to its pool or is switched off.
    /// </summary>
    internal static void ThreadsThrow(GameObject? thrower, GameObject? thrown) {
        if (thrower != null && thrown != null && thrown.activeSelf && ThreadsThrows()) {
            BlackThreadState.HandleDamagerSpawn(thrower, thrown);
        }
    }

    /// <summary>(0.7.4) Whether they are (thread_throw's twin skips it, which gives false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ThreadsThrows() => true;

    /// <summary>
    /// Whether a pool spawn's prefab is an enemy (in SSMP's registry, with health): spawned in the other games it would
    /// become a second enemy SSMP does not control, so those spawns stay the scene host's. The registry alone also
    /// takes the Last Judge's charge bombs (their name holds hers).
    /// </summary>
    private static bool IsEnemyPrefab(GameObject prefab) =>
        IsObjectInRegistry(prefab) && prefab.GetComponent<HealthManager>() != null;

    /// <summary>(coop) Whether a copy's FlingObjectsFromGlobalPoolTime replay ends when its copy is gone.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // fling_gone's twin switches it off with a patch
    internal static bool EndsGoneFlings() => true;

    /// <summary>
    /// Whether the copy a replayed spawn belongs to is gone (its room unloaded) or hidden (this game took the room
    /// over). Its replay runs on an object that outlives rooms, and the scene host's next state change, which ends it,
    /// never reaches a player who left: a friend who left a Tar Slug's room kept dropping tar in every room after.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool CopyGone(FsmStateAction action) =>
        action.Fsm.Owner == null || !action.Fsm.Owner.gameObject.activeInHierarchy;

    /// <summary>
    /// Where a pool spawn action puts its object: at its spawn point (moved by its position) turned as the spawn point
    /// or by its rotation, else at its position and rotation.
    /// </summary>
    private static (Vector3 Position, Vector3 Euler) PoolSpawnPlace(GameObject? spawnPoint, FsmVector3 position,
        FsmVector3 rotation, Vector3 defaultEuler) {
        if (spawnPoint != null) {
            var place = spawnPoint.transform.position + (position.IsNone ? Vector3.zero : position.Value);
            return (place, rotation.IsNone ? spawnPoint.transform.eulerAngles : rotation.Value);
        }

        return (position.IsNone ? Vector3.zero : position.Value, rotation.IsNone ? defaultEuler : rotation.Value);
    }
}
