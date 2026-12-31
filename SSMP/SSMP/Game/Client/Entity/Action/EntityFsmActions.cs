using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Random = UnityEngine.Random;
using Logger = SSMP.Logging.Logger;

// ReSharper disable NotAccessedField.Local
// ReSharper disable CollectionNeverUpdated.Local
// ReSharper disable AssignNullToNotNullAttribute
// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
// ReSharper disable ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
#pragma warning disable CS0618 // Type or member is obsolete
#pragma warning disable CS8600 // Converting null literal or possible null value to non-nullable type.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider
// adding the 'required' modifier or declaring as nullable.

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedParameter.Local

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// Static class containing method that transform FSM actions into network-able data and applying networked data
/// into the FSM actions implementations. 
/// </summary>
internal static partial class EntityFsmActions {
    /// <summary>
    /// The prefix of a method name that transforms an FSM action into network-able data.
    /// </summary>
    private const string GetMethodNamePrefix = "Get";

    /// <summary>
    /// The prefix of a method name that applies network data into an FSM action.
    /// </summary>
    private const string ApplyMethodNamePrefix = "Apply";

    /// <summary>
    /// Binding flags for accessing the private static methods in this class.
    /// </summary>
    private const BindingFlags StaticNonPublicFlags = BindingFlags.Static | BindingFlags.NonPublic;

    /// <summary>
    /// Set containing types of actions that are supported for transformation by a method in this class.
    /// </summary>
    public static readonly HashSet<Type> SupportedActionTypes = [];

    /// <summary>
    /// Event that is called when an entity is spawned from an object.
    /// </summary>
    public static event Func<EntitySpawnDetails, bool> EntitySpawnEvent;

    /// <summary>
    /// Dictionary mapping a type of an FSM action to the corresponding method info of the "get" method in this class.
    /// </summary>
    private static readonly Dictionary<Type, MethodInfo> TypeGetMethodInfos = new();

    /// <summary>
    /// Dictionary mapping a type of an FSM action to the corresponding method info of the "apply" method in this class.
    /// </summary>
    private static readonly Dictionary<Type, MethodInfo> TypeApplyMethodInfos = new();

    /// <summary>
    /// Dictionary containing queues of objects for a FSM action that has been executed on a host entity.
    /// Used to log the results of random calls to network to clients.
    /// </summary>
    private static readonly ConditionalWeakTable<FsmStateAction, Queue<object>> RandomActionValues = new();

    /// <summary>
    /// List of actions that are executing while in a state and need to be stopped again when the state is exited.
    /// </summary>
    private static readonly List<ActionInState> ActionsInState = [];

    /// <summary>(coop) Each copy FSM's last registered scene-host state and the frame it came (StaleStates).</summary>
    private static readonly ConditionalWeakTable<HutongGames.PlayMaker.Fsm, Tuple<string, int>> LastStates = new();

    /// <summary>(coop) The type of the action being applied, for StaleStates' log line.</summary>
    private static string? _applying;

    /// <summary>
    /// (coop) ILHooks for SpawnObjectFromGlobalPool.OnEnter and SpawnObjectFromGlobalPoolOverTime.OnUpdate: what they
    /// spawn told to ThrownComponent.Flung (the Last Judge's charge bombs).
    /// </summary>
    private static ILHook? _spawnPoolHook, _spawnPoolOverTimeHook;

    /// <summary>(coop, 0.7.1 hits) Hook for SpawnObjectFromGlobalPoolDelay.SpawnObject (TellDelayMade).</summary>
    private static Hook? _spawnPoolDelayHook;

    /// <summary>
    /// ILHook for FlingObjectsFromGlobalPool.OnEnter.
    /// </summary>
    private static ILHook? _flingPoolHook;

    /// <summary>
    /// ILHook for FlingObjectsFromGlobalPoolVel.OnEnter.
    /// </summary>
    private static ILHook? _flingPoolVelHook;

    /// <summary>
    /// ILHook for FlingObjectsFromGlobalPoolTime.OnUpdate.
    /// </summary>
    private static ILHook? _flingPoolTimeUpdateHook;

    /// <summary>
    /// (coop, 0.6 world A) ILHook for FlingObjectsFromGlobalPoolVelTime.OnUpdate: each fling told to ThrownComponent.Flung.
    /// </summary>
    private static ILHook? _flingPoolVelTimeUpdateHook;

    /// <summary>
    /// ILHook for FlingObjectsFromGlobalPoolTime.OnEnter (NOP emit).
    /// </summary>
    private static ILHook? _flingPoolTimeEnterNopHook;

    /// <summary>
    /// ILHook for GetRandomChild.DoGetRandomChild.
    /// </summary>
    private static ILHook? _getRandomChildHook;

    /// <summary>
    /// (coop) ILHook for SpawnRandomObjectsRadialV2.OnEnter: its count and each object's angle error stored.
    /// </summary>
    private static ILHook? _spawnRadialHook;

    /// <summary>
    /// ILHook for SpawnBloodTime.OnEnter (NOP emit).
    /// </summary>
    private static ILHook? _spawnBloodTimeNopHook;

    /// <summary>
    /// Static constructor that initializes the set and dictionaries by checking all methods in the class.
    /// </summary>
    /// <exception cref="Exception"></exception>
    static EntityFsmActions() {
        var methodInfos = typeof(EntityFsmActions).GetMethods(StaticNonPublicFlags);

        foreach (var methodInfo in methodInfos) {
            var parameterInfos = methodInfo.GetParameters();
            if (parameterInfos.Length != 2) {
                // Can't be a method that gets or applies entity network data
                continue;
            }

            // Filter out the base methods
            var parameterType = parameterInfos[1].ParameterType;
            if (parameterType.IsAbstract || !parameterType.IsSubclassOf(typeof(FsmStateAction))) {
                continue;
            }

            SupportedActionTypes.Add(parameterType);

            if (methodInfo.Name.StartsWith(GetMethodNamePrefix)) {
                TypeGetMethodInfos.Add(parameterType, methodInfo);
            } else if (methodInfo.Name.StartsWith(ApplyMethodNamePrefix)) {
                TypeApplyMethodInfos.Add(parameterType, methodInfo);
            } else {
                throw new Exception("Method was defined that does not adhere to the method naming");
            }
        }

        _flingPoolHook = new ILHook(
            typeof(FlingObjectsFromGlobalPool).GetMethod(
                nameof(FlingObjectsFromGlobalPool.OnEnter),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            FlingObjectsFromGlobalPoolOnEnter
        );
        _flingPoolVelHook = new ILHook(
            typeof(FlingObjectsFromGlobalPoolVel).GetMethod(
                nameof(FlingObjectsFromGlobalPoolVel.OnEnter),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            FlingObjectsFromGlobalPoolVelOnEnter
        );
        _flingPoolTimeUpdateHook = new ILHook(
            typeof(FlingObjectsFromGlobalPoolTime).GetMethod(
                "OnUpdate",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            FlingObjectsFromGlobalPoolTimeOnUpdate
        );
        _flingPoolVelTimeUpdateHook = new ILHook(
            typeof(FlingObjectsFromGlobalPoolVelTime).GetMethod(
                "OnUpdate",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            FlingObjectsFromGlobalPoolVelTimeOnUpdate
        );
        _spawnPoolHook = new ILHook(
            typeof(SpawnObjectFromGlobalPool).GetMethod(
                nameof(SpawnObjectFromGlobalPool.OnEnter),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            SpawnObjectFromGlobalPoolOnEnter
        );
        _spawnPoolOverTimeHook = new ILHook(
            typeof(SpawnObjectFromGlobalPoolOverTime).GetMethod(
                "OnUpdate",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            SpawnTold<SpawnObjectFromGlobalPoolOverTime>
        );
        _spawnPoolDelayHook = new Hook(
            typeof(SpawnObjectFromGlobalPoolDelay).GetMethod("SpawnObject", BindingFlags.NonPublic | BindingFlags.Instance)!,
            (Action<SpawnObjectFromGlobalPoolDelay> orig, SpawnObjectFromGlobalPoolDelay self) => {
                orig(self);
                TellDelayMade(self);
            }
        );
        _spawnRadialHook = new ILHook(
            typeof(SpawnRandomObjectsRadialV2).GetMethod(
                nameof(SpawnRandomObjectsRadialV2.OnEnter),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            SpawnRandomObjectsRadialV2OnEnter
        );
        _getRandomChildHook = new ILHook(
            typeof(GetRandomChild).GetMethod(
                "DoGetRandomChild",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            GetRandomChildOnDoGetRandomChild
        );

        // Register IL hooks for the OnEnter method of certain classes. These OnEnter methods do not
        // have a method body and thus no IL instructions (apart from ret). Hooking this in the FsmActionHooks class
        // will not work, so we emit a NOP instruction to the body to make it hookable
        _flingPoolTimeEnterNopHook = new ILHook(
            typeof(FlingObjectsFromGlobalPoolTime).GetMethod(
                nameof(FlingObjectsFromGlobalPoolTime.OnEnter),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            EmitNop
        );
        _spawnBloodTimeNopHook = new ILHook(
            typeof(SpawnBloodTime).GetMethod(
                nameof(SpawnBloodTime.OnEnter),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            )!,
            EmitNop
        );
        HookClipPicks();
        HeldHeroHook.Hook();
        HookTurns();
        HookDelayedPlays();
        HookParticleSwitches();
        return;

        // Register the IL hooks for modifying FSM action methods
        void EmitNop(ILContext il) => new ILCursor(il).Emit(OpCodes.Nop);
    }

    /// <summary>
    /// Gets network-able data from the given action and puts it in the given <see cref="EntityNetworkData"/> instance.
    /// </summary>
    /// <param name="data">The instance to put the data into.</param>
    /// <param name="action">The action to transform.</param>
    /// <returns>Whether from this action network-able data was made.</returns>
    /// <exception cref="InvalidOperationException">Thrown if there is no suitable method for the action and thus
    /// no network data is written.</exception>
    public static bool GetNetworkDataFromAction(EntityNetworkData data, FsmStateAction action) {
        var actionType = action.GetType();
        if (!TypeGetMethodInfos.TryGetValue(actionType, out var methodInfo)) {
            throw new InvalidOperationException(
                $"Given action type: {action.GetType()} does not have an associated method to get"
            );
        }

        if (AimsAtHero(action)) {
            // The random values its hook queued on entering are not sent, so must not be left for its next entry
            RandomActionValues.Remove(action);
            return false;
        }

        var returnObject = methodInfo.Invoke(
            null,
            StaticNonPublicFlags,
            null,
            [data, action],
            null!
        );

        // Return whether the return object is a bool and has the value 'true'
        return returnObject is true;
    }

    /// <summary>
    /// Reads networked data from the given instance and mimics the execution of the given FSM action.
    /// </summary>
    /// <param name="data">The instance from which to get the data.</param>
    /// <param name="action">The FSM action to mimic execution for.</param>
    /// <exception cref="InvalidOperationException">Thrown if there is no suitable method for the action and thus
    /// no FSM action will be mimicked.</exception>
    public static void ApplyNetworkDataFromAction(EntityNetworkData data, FsmStateAction action) {
        var actionType = action.GetType();
        if (!TypeApplyMethodInfos.TryGetValue(actionType, out var methodInfo)) {
            throw new InvalidOperationException(
                $"Given action type: {action.GetType()} does not have an associated method to apply"
            );
        }

        _applying = actionType.Name;
        try {
            methodInfo.Invoke(
                null,
                StaticNonPublicFlags,
                null,
                [data, action],
                null!
            );
        } catch (Exception e) {
            //Logger.Warn($"Apply method threw exception: {e.GetType()}, {e.Message}, {e.StackTrace}");

            e = e.InnerException;
            while (e != null) {
                //Logger.Warn($"  Inner exception: {e.GetType()}, {e.Message}, {e.StackTrace}");

                e = e.InnerException;
            }
        }
    }

    /// <summary>
    /// Checks whether the given game object is in the entity registry and can thus be registered as an entity in
    /// the system.
    /// </summary>
    /// <param name="gameObject">The game object to check for.</param>
    /// <returns>true if the given game object is in the entity registry; otherwise false.</returns>
    private static bool IsObjectInRegistry(GameObject gameObject) {
        // (coop) a plain pool spawn is no entity, though its name and FSM match one (PlainSpawns)
        return PlainSpawns.IsEntity(gameObject.GetInstanceID(), EntityRegistry.TryGetEntry(gameObject, out _));
    }

    /// <summary>(0.5) Whether a fling's object is sent whole, an EntitySpawn the other games build (PlainSpawns).</summary>
    private static bool IsFlungEntity(GameObject gameObject) => PlainSpawns.FlingSentWhole(
        IsObjectInRegistry(gameObject),
        EntityRegistry.TryGetEntry(gameObject, out var entry) &&
        PlainSpawns.OthersBuild(entry.Type, gameObject.name, EntitySpawner.CanSpawn(entry.Type))
    );

    /// <summary>
    /// Action types that only read an object into a variable, so the object they name is not acted on.
    /// </summary>
    private static readonly HashSet<Type> ReadOnlyActionTypes = [
        typeof(GetPosition), typeof(GetParent), typeof(GetChild), typeof(GetGrandParent), typeof(GetGrandparent),
        typeof(GetRandomChild), typeof(GetOwner), typeof(FindChild), typeof(FindNamedChild), typeof(FindAlertRange),
        typeof(BoolTestToGameObject), typeof(GetGuidReferenceHolderGameObject)
    ];

    /// <summary>
    /// Action types that only play a sound or a roar burst at an object: placed at the hero, the copy plays it at the
    /// other player's own place, which beats not hearing it (the Widow's bell-drop warnings, Sister Splinter's entrance).
    /// </summary>
    private static readonly HashSet<Type> SoundActionTypes = [
        typeof(PlayAudioEvent), typeof(PlayAudioEventRandom), typeof(PlayRandomAudioClipTable),
        typeof(PlayRandomAudioClipTableV2), // (0.7) the Swamp Barnacle's catch: the caught hero's voice
        typeof(PlayRandomAudioClipTableV3), // (0.7.1) the Cogwork Dancers' roar together, at the hero
        typeof(StartRoarEmitter), typeof(StartRoarEmitterV2)
    ];

    /// <summary>
    /// Per action type, the fields that name what it acts on: an owner-default object or an event's target, a
    /// <see cref="SetPositionToObject"/>'s or <see cref="SetPositionToObject2D"/>'s target to follow, a delayed or
    /// over-time pool spawn's or a fling's spawn point (a plain pool spawn sends the scene host's world place, so it
    /// lands where the host's did).
    /// </summary>
    private static readonly Dictionary<Type, FieldInfo[]> AimFields = new();

    /// <summary>
    /// Whether an action acts on, follows or spawns at this game's hero (the FSM's Hero, or one of the hero's children
    /// such as its HeroBox). On the scene host that is the scene host's own hero, while in another player's game the
    /// FSM's Hero is that player's own hero, so such an action stays the scene host's: copied, Lace's slam put a friend
    /// at her slam point, the Phantom's and the Widow's death scenes hid the friend, a Rosary Thief robbing the host
    /// flung rosaries from the friend, and the Phantom's stab and Moorwing's grab slashed the friend wherever she stood.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool AimsAtHero(FsmStateAction action) {
        var hero = HeroController.instance;
        var type = action.GetType();
        if (hero == null || ReadOnlyActionTypes.Contains(type) || PlaysSound(type)) {
            return false;
        }

        if (!AimFields.TryGetValue(type, out var fields)) {
            var spawns = type == typeof(SpawnObjectFromGlobalPoolDelay) || type == typeof(SpawnObjectFromGlobalPoolOverTime) ||
                         type == typeof(SpawnObjectFromGlobalPoolOverTimeV2) ||
                         type.Name.StartsWith("FlingObjectsFromGlobalPool");
            fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public).Where(f =>
                f.FieldType == typeof(FsmOwnerDefault) || f.FieldType == typeof(FsmEventTarget) ||
                f.FieldType == typeof(FsmGameObject) &&
                (spawns && f.Name == "spawnPoint" ||
                 (type == typeof(SetPositionToObject) || type == typeof(SetPositionToObject2D)) && f.Name == "targetObject")
            ).ToArray();
            AimFields[type] = fields;
        }

        foreach (var field in fields) {
            var aimed = field.GetValue(action) switch {
                FsmOwnerDefault owner => action.Fsm.GetOwnerDefaultTarget(owner),
                FsmEventTarget {
                    target: FsmEventTarget.EventTarget.GameObject or FsmEventTarget.EventTarget.GameObjectFSM
                } eventTarget => action.Fsm.GetOwnerDefaultTarget(eventTarget.gameObject),
                FsmGameObject gameObject => gameObject.Value,
                _ => null
            };
            if (aimed != null && aimed.transform.IsChildOf(hero.transform)) {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether an action type only plays a sound or a roar burst (<see cref="SoundActionTypes"/>).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool PlaysSound(Type type) => SoundActionTypes.Contains(type);

    /// <summary>
    /// Method to call the spawn event externally. TODO: refactor this into something more appropriate
    /// </summary>
    /// <param name="details">The spawn details for the event.</param>
    /// <returns>Whether an entity was registered from this spawn.</returns>
    public static void CallEntitySpawnEvent(EntitySpawnDetails details) {
        EntitySpawnEvent?.Invoke(details);
    }

    /// <summary>
    /// Emit intercept instruction on the next Unity Random Range() call for the given IL cursor.
    /// </summary>
    /// <param name="c">The cursor for the IL context of the method.</param>
    /// <typeparam name="TValue">The return type of the random call.</typeparam>
    /// <typeparam name="TObject">The type of the FSM state action in which the random call occurs.</typeparam>
    private static void EmitRandomInterceptInstructions<TValue, TObject>(ILCursor c)
        where TValue : notnull
        where TObject : FsmStateAction {
        // Goto the next call instruction for Random.Range()
        c.GotoNext(i => i.MatchCall(typeof(Random), "Range"));

        // Move the cursor after the call instruction
        c.Index++;

        // Push the current instance of the class onto the stack
        c.Emit(OpCodes.Ldarg_0);

        // Emit a delegate that pops the current random value off the stack and puts it back after some processing 
        c.EmitDelegate<Func<TValue, TObject, TValue>>((value, instance) => {
                // We need to check whether the game object that is being spawned with this action is not an object
                // managed by the system. Because if so, we do not store the random values because the action for it
                // is not being networked. Only the game object spawn is networked with an EntitySpawn packet directly.
                if (typeof(TObject).GetField(
                        "gameObject", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                    )?.GetValue(instance) is FsmGameObject fsmGameObject && fsmGameObject.Value != null &&
                    IsFlungEntity(fsmGameObject.Value)) {
                    return value;
                }

                if (!RandomActionValues.TryGetValue(instance, out var queue)) {
                    queue = new Queue<object>();
                    RandomActionValues.Add(instance, queue);
                }

                queue.Enqueue(value);

                return value;
            }
        );
    }

    /// <summary>
    /// (coop) IL edit for <see cref="SpawnRandomObjectsRadialV2"/>'s OnEnter: its Random.Range calls' results stored, the
    /// count (one int) and each object's angle error (one float, in its loop), for the scene host's get.
    /// </summary>
    private static void SpawnRandomObjectsRadialV2OnEnter(ILContext il) {
        try {
            var c = new ILCursor(il);
            EmitRandomInterceptInstructions<int, SpawnRandomObjectsRadialV2>(c);
            EmitRandomInterceptInstructions<float, SpawnRandomObjectsRadialV2>(c);
            // (0.7.4) each spike is told to the enemy's ThrownComponent (ThrownRule.Broke)
            c = new ILCursor(il);
            c.GotoNext(i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"));
            c.Index++;
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<GameObject, SpawnRandomObjectsRadialV2, GameObject>>((go, action) => {
                SSMP.Game.Client.Entity.Component.ThrownComponent.Burst(action.Fsm?.GameObject, go);
                return go;
            });
        } catch (Exception e) {
            Logger.Error($"Could not change SpawnRandomObjectsRadialV2#OnEnter IL:\n{e}");
        }
    }

    /// <summary>
    /// IL edit method for modifying the <see cref="FlingObjectsFromGlobalPool"/>
    /// <see cref="FlingObjectsFromGlobalPool.OnEnter"/> method to store the results of the random calls.
    /// </summary>
    private static void FlingObjectsFromGlobalPoolOnEnter(ILContext il) {
        try {
            // Create a cursor for this context
            var c = new ILCursor(il);

            // Emit instructions for Random.Range calls for 1 int and 4 floats 
            EmitRandomInterceptInstructions<int, FlingObjectsFromGlobalPool>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPool>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPool>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPool>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPool>(c);

            // Reset cursor
            c = new ILCursor(il);

            // Goto the next call instruction for ObjectPoolExtensions.Spawn
            c.GotoNext(i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"));

            // Move the cursor after the call instruction
            c.Index++;

            // Push the current instance of the class onto the stack
            c.Emit(OpCodes.Ldarg_0);

            // Emit a delegate that pops the spawned game object off the stack and uses it, then puts it back again
            c.EmitDelegate<Func<GameObject, FlingObjectsFromGlobalPool, GameObject>>((go, action) => {
                    //Logger.Debug($"Delegate of FlingObjectsFromGlobalPool: {go.name}");
                    // (coop) an enemy's throw's fling: followed from the scene host's game (FlungThrows)
                    SSMP.Game.Client.Entity.Component.ThrownComponent.Flung(action.Fsm.GameObject, go);
                    SSMP.Game.Client.Entity.Component.ThrownComponent.NotesFlung(action, go); // (coop, 0.7.4) ThrownRule
                    if (EntitySpawnEvent != null && EntitySpawnEvent.Invoke(
                            new EntitySpawnDetails {
                                Type = EntitySpawnType.FsmAction,
                                Action = action,
                                GameObject = go
                            }
                        )) {
                        //Logger.Debug("FlingObjectsFromGlobalPool IL spawned object is entity");
                    }

                    return go;
                }
            );
        } catch (Exception e) {
            Logger.Error($"Could not change FlingObjectsFromGlobalPool#OnEnter IL:\n{e}");
        }
    }

    /// <summary>
    /// IL edit method for modifying the <see cref="FlingObjectsFromGlobalPoolVel"/>
    /// <see cref="FlingObjectsFromGlobalPoolVel.OnEnter"/> method to store the results of the random calls.
    /// </summary>
    private static void FlingObjectsFromGlobalPoolVelOnEnter(ILContext il) {
        try {
            // Create a cursor for this context
            var c = new ILCursor(il);

            // Emit instructions for Random.Range calls for 1 int and 4 floats 
            EmitRandomInterceptInstructions<int, FlingObjectsFromGlobalPoolVel>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPoolVel>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPoolVel>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPoolVel>(c);
            EmitRandomInterceptInstructions<float, FlingObjectsFromGlobalPoolVel>(c);

            // Reset cursor
            c = new ILCursor(il);

            // Goto the next call instruction for ObjectPoolExtensions.Spawn
            c.GotoNext(i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"));

            // Move the cursor after the call instruction
            c.Index++;

            // Push the current instance of the class onto the stack
            c.Emit(OpCodes.Ldarg_0);

            // Emit a delegate that pops the spawned game object off the stack and uses it, then puts it back again
            c.EmitDelegate<Func<GameObject, FlingObjectsFromGlobalPoolVel, GameObject>>((go, action) => {
                    Logger.Debug($"Delegate of FlingObjectsFromGlobalPoolVel: {go.name}");
                    if (EntitySpawnEvent != null && EntitySpawnEvent.Invoke(
                            new EntitySpawnDetails {
                                Type = EntitySpawnType.FsmAction,
                                Action = action,
                                GameObject = go
                            }
                        )) {
                        //Logger.Debug("FlingObjectsFromGlobalPoolVel IL spawned object is entity");
                    }

                    return go;
                }
            );
        } catch (Exception e) {
            Logger.Error($"Could not change FlingObjectsFromGlobalPoolVel#OnEnter IL:\n{e}");
        }
    }

    /// <summary>
    /// IL edit method for modifying the <see cref="FlingObjectsFromGlobalPoolTime"/>
    /// <see cref="FlingObjectsFromGlobalPoolTime.OnUpdate"/> method to network the repeated spawning of objects.
    /// </summary>
    private static void FlingObjectsFromGlobalPoolTimeOnUpdate(ILContext il) {
        try {
            // Create a cursor for this context
            var c = new ILCursor(il);

            // Goto the next call instruction for Random.Range()
            c.GotoNext(i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"));

            // Move the cursor after the call instruction
            c.Index++;

            // Push the current instance of the class onto the stack
            c.Emit(OpCodes.Ldarg_0);

            // Emit a delegate that pops the spawned object off the stack and pushes it onto it again
            c.EmitDelegate<Func<GameObject, FlingObjectsFromGlobalPoolTime, GameObject>>((gameObject, action) => {
                    // (coop, 0.6 enemies B) an enemy's throw's fling: followed from the scene host's game (FlungThrows)
                    SSMP.Game.Client.Entity.Component.ThrownComponent.Flung(action.Fsm?.GameObject, gameObject);
                    EntitySpawnEvent?.Invoke(
                        new EntitySpawnDetails {
                            Type = EntitySpawnType.FsmAction,
                            Action = action,
                            GameObject = gameObject
                        }
                    );

                    return gameObject;
                }
            );
        } catch (Exception e) {
            Logger.Error($"Could not change FlingObjectsFromGlobalPoolTime#OnUpdate IL:\n{e}");
        }
    }

    /// <summary>
    /// (coop, 0.6 world A) IL edit for FlingObjectsFromGlobalPoolVelTime.OnUpdate: each flung object told to
    /// ThrownComponent.Flung, so a listed fling (FlungThrows: Plasmified Zango's Lifeblood Projectiles) is followed in
    /// the scene host's game; each game flung its own at its own random speed (NOTES 1098, 1260).
    /// </summary>
    private static void FlingObjectsFromGlobalPoolVelTimeOnUpdate(ILContext il) {
        try {
            var c = new ILCursor(il);
            var found = 0;
            while (c.TryGotoNext(MoveType.After, i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"))) {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<GameObject, FlingObjectsFromGlobalPoolVelTime, GameObject>>((go, action) => {
                    SSMP.Game.Client.Entity.Component.ThrownComponent.Flung(action.Fsm?.GameObject, go);
                    return go;
                });
                found++;
            }

            if (found == 0) Logger.Error("No ObjectPoolExtensions.Spawn call in FlingObjectsFromGlobalPoolVelTime to hook");
        } catch (Exception e) {
            Logger.Error($"Could not change FlingObjectsFromGlobalPoolVelTime#OnUpdate IL:\n{e}");
        }
    }

    /// <summary>
    /// (coop) IL edit for SpawnObjectFromGlobalPool.OnEnter: each spawn told (SpawnTold), and in the other games a
    /// followed throw's own spawn left out before it spawns anything (ThrownComponent.SkipsOwnFling), its stored
    /// object emptied so the state's next actions (the corpse's SetVelocity2d) find none.
    /// </summary>
    private static void SpawnObjectFromGlobalPoolOnEnter(ILContext il) {
        SpawnTold<SpawnObjectFromGlobalPool>(il);
        try {
            var c = new ILCursor(il);
            var spawns = c.DefineLabel();
            c.Emit(OpCodes.Ldarg_0);
            c.EmitDelegate<Func<SpawnObjectFromGlobalPool, bool>>(action => {
                if (!SSMP.Game.Client.Entity.Component.ThrownComponent.SkipsOwnFling(
                        action.Fsm?.GameObject, action.gameObject?.Value)) {
                    return false;
                }

                if (action.storeObject != null) action.storeObject.Value = null;
                action.Finish();
                return true;
            });
            c.Emit(OpCodes.Brfalse, spawns);
            c.Emit(OpCodes.Ret);
            c.MarkLabel(spawns);
        } catch (Exception e) {
            Logger.Error($"Could not change SpawnObjectFromGlobalPool#OnEnter IL:\n{e}");
        }
    }

    /// <summary>
    /// (coop) IL edit for a pool spawn action: each object it spawns (after each ObjectPoolExtensions.Spawn call) told to
    /// ThrownComponent.Flung with the object whose FSM spawned it.
    /// </summary>
    private static void SpawnTold<T>(ILContext il) where T : FsmStateAction {
        try {
            var c = new ILCursor(il);
            var found = 0;
            while (c.TryGotoNext(MoveType.After, i => i.MatchCall(typeof(ObjectPoolExtensions), "Spawn"))) {
                c.Emit(OpCodes.Ldarg_0);
                c.EmitDelegate<Func<GameObject, T, GameObject>>((go, action) => {
                    SSMP.Game.Client.Entity.Component.ThrownComponent.Flung(action.Fsm?.GameObject, go);
                    TellCatchSphere(action, go);
                    if (action is SpawnObjectFromGlobalPoolOverTime overTime) TellDrop(overTime);
                    return go;
                });
                found++;
            }

            if (found == 0) Logger.Error($"No ObjectPoolExtensions.Spawn call in {typeof(T).Name} to hook");
        } catch (Exception e) {
            Logger.Error($"Could not change {typeof(T).Name} IL:\n{e}");
        }
    }

    /// <summary>
    /// (coop, 0.7 looks, C10) A thread sphere a pool spawn action put at this game's own hero (its wound's Multihit, the
    /// Phantom's Stabbing) told to <see cref="CatchSpheres"/>, which sends it to that player's copies.
    /// </summary>
    private static void TellCatchSphere(FsmStateAction action, GameObject go) {
        var kind = CatchSpheres.Kind(go ? go.name : null);
        if (kind == 0) return;
        var at = action switch {
            SpawnObjectFromGlobalPool once => once.spawnPoint?.Value,
            SpawnObjectFromGlobalPoolOverTime overTime => overTime.spawnPoint?.Value,
            _ => null
        };
        var hero = HeroController.instance;
        if (hero != null && at != null && at.transform.IsChildOf(hero.transform)) CatchSpheres.Spawned(kind);
    }

    /// <summary>
    /// IL edit method for modifying the <see cref="GetRandomChild"/> DoGetRandomChild
    /// method to store the results of the random calls.
    /// </summary>
    private static void GetRandomChildOnDoGetRandomChild(ILContext il) {
        try {
            // Create a cursor for this context
            var c = new ILCursor(il);

            // Emit instructions for Random.Range calls for 1 int and 4 floats 
            EmitRandomInterceptInstructions<int, GetRandomChild>(c);
        } catch (Exception e) {
            Logger.Error($"Could not change GetRandomChild#DoGetRandomChild IL:\n{e}");
        }
    }

    /// <summary>
    /// Register a state change for the given FSM. Will propagate this change to all actions that are running in
    /// that state.
    /// </summary>
    /// <param name="fsm">The FSM that changed states.</param>
    /// <param name="stateName">The name of the state that was changed to.</param>
    public static void RegisterStateChange(HutongGames.PlayMaker.Fsm fsm, string stateName) {
        //Logger.Debug($"RegisterStateChange: {fsm.Name}, {stateName}");
        LastStates.Remove(fsm);
        LastStates.Add(fsm, Tuple.Create(stateName, Time.frameCount));

        // (coop) the entered state's own plays registered already: an emitter it plays too is left playing (InStateStops)
        var registered = ActionsInState.Where(a => a.Fsm == fsm).Select(a => (a.StateName, a.Emitter)).ToList();
        for (var i = ActionsInState.Count - 1; i >= 0; i--) {
            var actionInState = ActionsInState[i];

            //Logger.Debug($"  Action in state: {actionInState.Fsm.Name}, {actionInState.StateName}");

            if (actionInState.Fsm == fsm && actionInState.StateName != stateName) {
                //Logger.Debug("EntityFsmActions: state changed, cancelling action in state");
                // (coop, 0.7) left by FINISHED: the host made every spawn, so the copy's waits run on (DelaySpawns); a
                // skip to a state only FINISHED leads to as well (RunsOutPastSkip), the delayed one-shots' too
                if ((actionInState.DelayedSpawns || actionInState.RunsOutByFinish) &&
                    (DelaySpawns.RunsOutPastExit(EventsTo(fsm, actionInState.StateName, stateName)) ||
                     DelaySpawns.RunsOutPastSkip(OwnEvents(fsm, actionInState.StateName), ReachedByOwn(fsm, actionInState.StateName, stateName)))) {
                    ActionsInState.RemoveAt(i);
                    continue;
                }

                actionInState.ExitState(actionInState.Emitter == null ||
                                        InStateStops.Stops(actionInState.Emitter, stateName, registered));
                ActionsInState.RemoveAt(i);
            }
        }
    }

    /// <summary>(coop, 0.7.4) A copy is switched off: what its states still have running ends (CopyOff).</summary>
    public static void EndCopyActions(GameObject copy, bool takenOver) {
        foreach (var running in ActionsInState.Where(a => a.Fsm.GameObject != null &&
                     a.Fsm.GameObject.transform.IsChildOf(copy.transform) &&
                     CopyOff.Ends(takenOver, a.Fsm.RestartOnEnable, a.DelayedSpawns || a.RunsOutByFinish)).ToList()) {
            ActionsInState.Remove(running);
            running.ExitState();
        }
    }

    /// <summary>(coop, 0.7) The events of a state's transitions, and of the FSM's global ones, that lead to
    /// <paramref name="next"/> (DelaySpawns.RunsOutPastExit).</summary>
    private static IEnumerable<string?> EventsTo(HutongGames.PlayMaker.Fsm fsm, string state, string next) =>
        (fsm.GetState(state)?.Transitions ?? []).Concat(fsm.GlobalTransitions ?? [])
        .Where(t => t.ToState == next).Select(t => t.EventName);

    /// <summary>(coop, 0.7 hits) The events of a state's own transitions (DelaySpawns.RunsOutPastSkip).</summary>
    private static IEnumerable<string?> OwnEvents(HutongGames.PlayMaker.Fsm fsm, string state) =>
        (fsm.GetState(state)?.Transitions ?? []).Select(t => t.EventName);

    /// <summary>(coop, 0.7 hits) Whether <paramref name="next"/> is reached from <paramref name="state"/> by the FSM's own
    /// transitions and is no global transition's target (DelaySpawns.RunsOutPastSkip).</summary>
    private static bool ReachedByOwn(HutongGames.PlayMaker.Fsm fsm, string state, string next) =>
        !(fsm.GlobalTransitions ?? []).Any(t => t.ToState == next) &&
        StaleStates.Steps(state, next, s => fsm.GetState(s)?.Transitions.Select(t => t.ToState) ?? Enumerable.Empty<string>(),
            []) < int.MaxValue;

    /// <summary>(coop, 0.5.1 enemies B) Before a switch of an object replayed for a state, a pending reset of that object
    /// registered in another state of the same FSM runs, as the scene host ran it on leaving that state, before the
    /// switch (LaterSwitches: the Unravelled's Charge Collider, conductor_charge).</summary>
    private static void RunEarlyResets(HutongGames.PlayMaker.Fsm fsm, string state, GameObject target) {
        for (var i = ActionsInState.Count - 1; i >= 0; i--) {
            var actionInState = ActionsInState[i];
            if (actionInState.Fsm != fsm || actionInState.Target == null ||
                !LaterSwitches.RunsFirst(actionInState.StateName, actionInState.Target, state, target)) continue;
            actionInState.ExitState();
            ActionsInState.RemoveAt(i);
        }
    }

    /// <summary>
    /// Class that keeps track of an action that executes while in a certain state of the FSM.
    /// </summary>
    private class ActionInState {
        /// <summary>
        /// The FSM of the action that is executing.
        /// </summary>
        public HutongGames.PlayMaker.Fsm Fsm { get; init; }

        /// <summary>
        /// The name of the state in which this action executes.
        /// </summary>
        public string StateName { get; init; }

        /// <summary>
        /// The coroutine that should be stopped when the state is exited.
        /// </summary>
        public Coroutine Coroutine { private get; init; }

        /// <summary>
        /// The action that should be executed when the state is exited.
        /// </summary>
        public System.Action ExitAction { private get; init; }

        /// <summary>(coop) The emitter an in-state particle play started, kept by a next state that plays it too.</summary>
        public object? Emitter { get; init; }

        /// <summary>(coop, 0.4.1) A replay of delayed spawns: stale, it runs out its delays (StaleStates.RunsOut).</summary>
        public bool DelayedSpawns { get; init; }

        /// <summary>(coop, 0.7 hits) A delayed one-shot: it runs out past an exit only FINISHED leads to, as delayed spawns
        /// do (DelaySpawns.RunsOutPastExit, RunsOutPastSkip), and is not run out as a stale replay.</summary>
        public bool RunsOutByFinish { get; init; }

        /// <summary>(coop, 0.5.1) The object an activation's reset switches back (LaterSwitches).</summary>
        public GameObject? Target { get; init; }

        /// <summary>(coop, 0.7.2) The action of a repeating shake, which ends its own earlier one (RepeatedShakes).</summary>
        public FsmStateAction? Repeating { get; init; }

        /// <summary>
        /// Register this action by adding it to the list.
        /// </summary>
        public void Register() {
            // (coop) an entry whose FSM's object is gone (its room unloaded in the state) never sees a state change: drop
            // it, or every late copy's in-state effect (LateEffects) stays behind (static_growth: 10 to 20 over 10 hops)
            ActionsInState.RemoveAll(a => a.Fsm.GameObject == null);
            foreach (var earlier in ActionsInState.Where(a => RepeatedShakes.Replaces(Repeating, a.Repeating)).ToList()) {
                earlier.ExitState();
                ActionsInState.Remove(earlier);
            }

            // (coop) its state left already in this update (applied before the actions): it ends as it starts
            var runsOut = StaleStates.RunsOut(DelayedSpawns);
            if (LastStates.TryGetValue(Fsm, out var last) && last.Item2 == Time.frameCount &&
                !StaleStates.Keeps(StaleStates.Left(last.Item1, last.Item2, StateName, Time.frameCount, Steps), runsOut,
                    () => { if (Coroutine != null) MonoBehaviourUtil.Instance.StopCoroutine(Coroutine); }, ExitAction)) {
                Logger.Info($"StaleStates: {(runsOut ? "runs out unkept" : "ended at once")}: {Fsm.GameObject?.name} {Fsm.Name}, state {StateName} " +
                            $"(the host in {last.Item1}), action {_applying}, room {Fsm.GameObject?.scene.name}");
                return;
            }

            ActionsInState.Add(this);
        }

        /// <summary>(coop) Transitions from one of its FSM's states to another, fewest first (StaleStates).</summary>
        private int Steps(string from, string to) => StaleStates.Steps(from, to,
            s => Fsm.GetState(s)?.Transitions.Select(t => t.ToState) ?? Enumerable.Empty<string>(),
            Fsm.GlobalTransitions.Select(t => t.ToState).ToList());

        /// <summary>
        /// Call when the state is exited, will stop the coroutine and execute the exit action.
        /// </summary>
        /// <param name="runAction">(coop) Whether its exit action runs: not for an emitter the entered state plays too.</param>
        public void ExitState(bool runAction = true) {
            if (Coroutine != null) {
                MonoBehaviourUtil.Instance.StopCoroutine(Coroutine);
            }

            if (runAction) ExitAction?.Invoke();
        }
    }
}
