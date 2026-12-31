using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using SSMP.Collection;
using SSMP.Fsm;
using SSMP.Game.Client.Entity.Action;
using SSMP.Game.Client.Entity.Component;
using SSMP.Game.Client.Save;
using SSMP.Networking;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Math_Vector2 = SSMP.Math.Vector2;

//using Logger = SSMP.Logging.Logger;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
#pragma warning disable CS8604 // Possible null reference argument.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
#pragma warning disable CS0618 // Type or member is obsolete
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
#pragma warning disable CS0414 // Field is assigned but its value is never used

namespace SSMP.Game.Client.Entity;

/// <summary>
/// A networked entity that is either sending behaviour updates to the server or is entirely controlled by
/// updates from the server.
/// </summary>
internal class Entity {
    /// <summary>
    /// The scene object each client object made at the scene's root stands in for.
    /// </summary>
    private static readonly ConditionalWeakTable<GameObject, GameObject> Originals = new();

    /// <summary>(coop, 0.7 looks) Each original's copy, the other way round from Originals (CopyOf).</summary>
    private static readonly ConditionalWeakTable<GameObject, GameObject> Copies = new();

    /// <summary>(coop, 0.7.4) The number of the entity an original or a copy is (NumberOf).</summary>
    private static readonly ConditionalWeakTable<GameObject, object> Numbers = new();

    /// <summary>
    /// The net client for networking.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// MonoMod hook for tk2dSpriteAnimator.Play.
    /// </summary>
    private Hook? _spriteAnimatorPlayHook;

    /// <summary>
    /// MonoMod hook for ObjectPool.Recycle.
    /// </summary>
    private Hook? _objectPoolRecycleHook;

    /// <summary>
    /// MonoMod hook for ActivateGameObject.OnEnter.
    /// </summary>
    private Hook? _activateGameObjectHook;

    /// <summary>
    /// (coop) One hook on each of those three game-wide methods for every entity, which finds its entity by the object
    /// (SharesHooks): a hook per entity made MonoMod compile and pin a method for each enemy copy, about 180 a room and
    /// none ever freed (11,000 in a 30-minute walk, optimization lead 1), and ran every sprite animation in the game
    /// through one layer per live copy. Each map holds an entity only while its own hook would have been on.
    /// </summary>
    private static readonly Dictionary<tk2dSpriteAnimator, Entity> Animated = new(ByReference<tk2dSpriteAnimator>.Instance);

    /// <summary>(coop) Each entity's client object, which the pool must not recycle (SharesHooks).</summary>
    private static readonly Dictionary<GameObject, Entity> CopyObjects = new(ByReference<GameObject>.Instance);

    /// <summary>(coop) Each entity's host object until its scene host is known (SharesHooks).</summary>
    private static readonly Dictionary<GameObject, Entity> HeldHosts = new(ByReference<GameObject>.Instance);

    /// <summary>(coop) The three shared hooks, made with the first entity and kept for the session (SharesHooks).</summary>
    private static Hook? _sharedPlayHook, _sharedRecycleHook, _sharedActivateHook;

    /// <summary>
    /// Whether the entity has a parent entity.
    /// </summary>
    private readonly bool _hasParent;
    private readonly bool _nativeFlock;
    private readonly bool _uninterruptedStartup;

    /// <summary>(coop, 0.5 enemies B) SSMP leaves its original running until its scene host is known
    /// (NativeStartup.KeepsRunning, or a native flock): a late load's scene client sets it up then.</summary>
    internal bool KeepsStartupRunning => _uninterruptedStartup;

    /// <summary>(coop, 0.5 enemies B) Its original is in an arena's wave (a BattleWave above it).</summary>
    private readonly bool _inBattleWave;

    /// <summary>
    /// The ID of the entity.
    /// </summary>
    public ushort Id { get; }

    /// <summary>
    /// The type of the entity.
    /// </summary>
    public EntityType Type { get; }

    /// <summary>
    /// Host-client pair for the game objects.
    /// </summary>
    public HostClientPair<GameObject> Object { get; }

    /// <summary>
    /// Gets the list of PlayMaker FSMs on the host game object.
    /// </summary>
    public List<PlayMakerFSM> HostFsms => _fsms.Host;

    /// <summary>
    /// Gets the list of PlayMaker FSMs on the client game object.
    /// </summary>
    public List<PlayMakerFSM> ClientFsms => _fsms.Client;

    /// <summary>
    /// Host-client pair for the sprite animators.
    /// </summary>
    private readonly HostClientPair<tk2dSpriteAnimator> _animator;

    /// <summary>
    /// Bi-directional lookup for animation clip names to IDs.
    /// </summary>
    private readonly BiLookup<string, byte> _animationClipNameIds;

    /// <summary>
    /// Host-client pair for the lists of FSMs on the entity.
    /// </summary>
    private readonly HostClientPair<List<PlayMakerFSM>> _fsms;

    /// <summary>
    /// Dictionary mapping data types to entity components.
    /// </summary>
    private readonly Dictionary<EntityComponentType, EntityComponent> _components;

    /// <summary>
    /// The component that moves copies of what this enemy spawns where the scene host's go, if it spawns from the pool.
    /// </summary>
    internal ThrownComponent? Thrown =>
        _components.TryGetValue(EntityComponentType.Thrown, out var component) ? component as ThrownComponent : null;

    private FlockComponent? Flock =>
        _components.TryGetValue(EntityComponentType.Flock, out var component) ? component as FlockComponent : null;

    /// <summary>
    /// Unique list of components that require periodic update calls on the host.
    /// </summary>
    private readonly List<EntityComponent> _updatableComponents;

    /// <summary>
    /// Dictionary mapping FSM actions to their entity action data instances.
    /// </summary>
    private readonly Dictionary<FsmStateAction, HookedEntityAction> _hookedActions;

    /// <summary>(coop, 0.7.1 hits) While MakeHost enters the states the scene host's game had: what their CreateObjects
    /// made, reported once the original is this game's own (TakeoverStates.ReportsSpawnAtTakeover).</summary>
    private List<CreateObject>? _takeoverCreates;

    /// <summary>
    /// (coop) Each host FSM's Fsm as its actions were hooked; a template FSM's Init replaces it (TemplateRehook).
    /// </summary>
    private readonly Dictionary<PlayMakerFSM, HutongGames.PlayMaker.Fsm> _hookedFsms = new();

    /// <summary>(coop, 0.7.3) Each copy's FSM's Fsm as its Init was run; its own Init replaces it (KeepFound).</summary>
    private readonly Dictionary<PlayMakerFSM, HutongGames.PlayMaker.Fsm> _initFsms = new();

    /// <summary>(coop, 0.7.3) A wind clam's copy's own air (ClamWind), else null.</summary>
    private GameObject? _wind;

    /// <summary>
    /// Set of FSM action types that have been hooked to prevent duplicate hooks.
    /// </summary>
    private readonly HashSet<Type> _hookedTypes;

    /// <summary>
    /// Whether the unity game object for the host entity was originally active.
    /// </summary>
    private bool _originalIsActive;

    /// <summary>
    /// Whether the entity is controlled, i.e. in control by updates from the server.
    /// </summary>
    private bool _isControlled;

    /// <summary>(coop, 0.4 enemies Task 6) A copy that follows its scripted death (SpecialDeath.KindFollows): its health
    /// manager, when it was first seen dead here, and when the scene host's hide that waits for its death came
    /// (HideWaits); null otherwise.</summary>
    private HealthManager? _followedDeath;
    private int _followedStartHp;
    private float? _seenDeadAt;
    private float? _hideCameAt;

    /// <summary>(coop) The renderer's enabled the scene host sent with a hide that waits for the copy's death, applied
    /// with that hide: the Wasp turns its renderer off in the frame it is hidden, and applied at once it left the copy
    /// undrawn at 5 health and its death never shown (wasp_drop, Stage 2). A renderer-off that comes before the hide,
    /// with the copy's death not yet shown, waits as a hide would from when it came (_rendererCameAt; the fresh proof
    /// 2026-11-18_120931, Shellwood_01: undrawn at 5 health 7 ms before its death and hide came). Null when none is
    /// held.</summary>
    private bool? _heldRendererOn;
    private float? _rendererCameAt;

    /// <summary>Where the room placed the original (MakeHost runs its init states there).</summary>
    private readonly Vector3 _spawnPosition;

    /// <summary>
    /// Whether the scene host is determined, or alternatively whether the entity has been determined to be a host or client entity.
    /// </summary>
    private bool _isSceneHostDetermined;

    /// <summary>
    /// The last position of the entity.
    /// </summary>
    private Vector3 _lastPosition;

    /// <summary>(coop, 0.5 enemies A) When the place last went because it changed (unscaled time), and its resends
    /// since (PlaceResend); none before a first send.</summary>
    private float _placeSentAt;

    private int _placeResends = PlaceResend.AfterMs.Length;

    /// <summary>(coop, 0.5.1 enemies A) Whether this entity's "inactive" kept home while leaving was logged.</summary>
    private bool _leaveMuteLogged;

    /// <summary>
    /// The last scale of the entity.
    /// </summary>
    private Vector3 _lastScale;
    private float _lastScaleRefresh;

    /// <summary>(coop, 0.7.1, print only) The copy's facing as TurnLog last saw it; NaN before the first look.</summary>
    private float _turnSeenX = float.NaN;

    /// <summary>
    /// Whether the game object for the entity was last active.
    /// </summary>
    private bool _lastIsActive;

    /// <summary>(coop, 0.7 looks) stale_turn's forced loss of the active state (TurnOrder.SendsInOrder skipped): the
    /// state before the last change, sent again <see cref="LateActiveS"/> s after it, in a later packet, as a lost
    /// packet's resend comes. Null in play.</summary>
    private bool? _lateActive;

    /// <summary>When <see cref="_lateActive"/> goes.</summary>
    private float _lateActiveAt;

    /// <summary>(coop, 0.7 looks, NOTES 2207) The active state's numbers (TurnOrder): those it sends as scene host and
    /// the last it applied as a copy. A lost "off" resent by SSMP after the newer "on" left the copy off for good, as
    /// the scene host sends its state only when it changes.</summary>
    private readonly TurnStamp _activeStamp = new();

    /// <summary>(coop, 0.7.1 hits) It came with a scene loaded after its room (a boss scene), and no scene host's active
    /// state is known for it yet: a takeover uses its original's own (TakeoverStates.ActiveAtTakeover).</summary>
    internal bool ActiveUnknown { private get; set; }

    /// <summary>The last active state's stamp sent, and <see cref="_lateActive"/>'s.</summary>
    private (uint, ushort)? _activeSent;

    private (uint, ushort) _lateStamp;

    /// <summary>After a change, when its forced late resend goes: past SSMP's slow send interval (50 ms), so it rides
    /// a packet of its own.</summary>
    private const float LateActiveS = 0.1f;

    /// <summary>
    /// Whether to allow the client entity to animate itself.
    /// </summary>
    private bool _allowClientAnimation;
    private uint _childAnimationEpoch;
    private ushort _childAnimationOrder;
    private int _lastChildAnimationOrder = -1;

    /// <summary>(coop, 0.7 looks) Whether each of the hidden original's FSM components was on when it was held off
    /// (HiddenFsms); null while not held.</summary>
    private bool[]? _heldFsms;

    /// <summary>
    /// List of snapshots for each FSM of a host entity that contain latest values for state and FSM variables.
    /// Used to check whether state/variables change and to update the server accordingly.
    /// </summary>
    private readonly List<FsmSnapshot> _fsmSnapshots;

    public Entity(
        NetClient netClient,
        ushort id,
        EntityType type,
        GameObject hostObject,
        GameObject clientObject = null,
        params EntityComponentType[] types
    ) {
        _netClient = netClient;
        Id = id;

        Type = type;
        _nativeFlock = type == EntityType.Brushflit && FlockCopies.TracksFlockCopies();
        _inBattleWave = hostObject.GetComponentInParent<BattleWave>(true) != null;
        _uninterruptedStartup = _nativeFlock || NativeStartup.KeepsRunning(type, _inBattleWave) ||
                                type == EntityType.Gloomsac && EntitySpawnRules.RegistersRunning(type, ControlState(hostObject));

        _isControlled = true;
        _spawnPosition = hostObject.transform.position;

        if (clientObject == null) {
            Object = new HostClientPair<GameObject> {
                Host = hostObject,
                Client = UnityEngine.Object.Instantiate(
                    hostObject,
                    hostObject.transform.position,
                    hostObject.transform.rotation
                )
            };

            if (FollowedCorpses.LetsEnemiesOut(hostObject.name)) {
                Object.Client.GetComponent<EnemyDeathEffects>()?.PreInstantiate();
            }

            DestroyManagedChildren(Object.Client);
            DropPreMade(Object.Client);
            // (coop, 0.5 enemies A E7) its own local-space clamp read its root place against the original's local limits
            foreach (var clamp in Object.Client.GetComponents<ConstrainPosition>()) {
                if (CopyClamps.Frees(true, clamp.localSpace)) clamp.enabled = false;
            }
            Originals.Add(Object.Client, hostObject);
            if (OffProbe.On) OffProbe.Made(Object.Client, hostObject);  // (coop, 0.7 hits) print only, NOTES 1823
            Copies.Remove(hostObject);
            Copies.Add(hostObject, Object.Client);

            _hasParent = false;
        } else {
            Object = new HostClientPair<GameObject> {
                Host = hostObject,
                Client = clientObject
            };

            _hasParent = true;
        }

        foreach (var body in new[] { Object.Host, Object.Client }) {
            Numbers.Remove(body);
            Numbers.Add(body, id);
        }

        Object.Client.transform.localScale = _lastScale = _hasParent
            ? Object.Host.transform.localScale
            : Object.Host.transform.lossyScale;

        // Store whether the host object was active and set it not active until we know if we are scene host
        _originalIsActive = Object.Host.activeSelf;

        _lastIsActive = _hasParent ? Object.Host.activeSelf : Object.Host.activeInHierarchy;

        //Logger.Info(
        //    $"Entity '{Object.Host.name}' was original active: {_originalIsActive}, last active: {_lastIsActive}"
        //);

        // Add a position interpolation component to the enemy so we can smooth out position updates
        // (coop, 0.3.21) not carried past the last place sent (CopyStopRule)
        Object.Client.AddComponent<PredictiveInterpolation>().EnemyCopy = true;

        // Register an update event to send position updates and check for certain value changes
        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdate;
        if (CopyLandings.SendsWithClip(Type, Object.Client.scene.name)) MonoBehaviourUtil.OnFrameEnding += OnFrameEnding;
        // (coop, 0.7 hits) a copy carrying the game's ConstrainPosition gets SSMP's placed spot back before each physics
        // step (CopyClamps.PlacesForPhysics): the clamp is for drawing, as in the scene host's game
        _clamps = Object.Client.GetComponents<ConstrainPosition>();
        if (_clamps.Length > 0) MonoBehaviourUtil.Instance.OnFixedUpdateEvent += OnFixedUpdate;

        _animator = new HostClientPair<tk2dSpriteAnimator> {
            Host = Object.Host.GetComponent<tk2dSpriteAnimator>(),
            Client = Object.Client.GetComponent<tk2dSpriteAnimator>()
        };
        ListenToWalker();
        CopyPresses.Listen(Object.Host, SendBonePress);
        PropHits.Listen(Object.Host, SendPropHit);
        if (_animator.Host != null) {
            _animationClipNameIds = new BiLookup<string, byte>();

            var index = 0;
            foreach (var animationClip in _animator.Host.Library.clips) {
                if (_animationClipNameIds.ContainsFirst(animationClip.name)) {
                    continue;
                }

                _animationClipNameIds.Add(animationClip.name, (byte) index++);

                if (index > byte.MaxValue) {
                    //Logger.Error($"Too many animation clips to fit in a byte for entity: {Object.Client.name}");
                    break;
                }
            }

            if (SharesHooks()) {
                Animated[_animator.Host] = this;
                if (_animator.Client != null) Animated[_animator.Client] = this;
            } else {
                _spriteAnimatorPlayHook = new Hook(PlayMethod, OnAnimationPlayed);
            }
        }

        // Always disallow the client object from being recycled, because it will simply be destroyed
        // Register a hook for the ActivateGameObject action to update the active state of the host game object
        // before scene host is determined
        if (SharesHooks()) {
            CopyObjects[Object.Client] = this;
            HeldHosts[Object.Host] = this;
            MakeSharedHooks();
        } else {
            _objectPoolRecycleHook = new Hook(RecycleMethod, ObjectPoolOnRecycleGameObject);
            _activateGameObjectHook = new Hook(ActivateMethod, OnDoActivateGameObject);
        }

        _fsms = new HostClientPair<List<PlayMakerFSM>> {
            Host = Object.Host.GetComponents<PlayMakerFSM>().ToList(),
            Client = Object.Client.GetComponents<PlayMakerFSM>().ToList()
        };

        _hookedActions = new Dictionary<FsmStateAction, HookedEntityAction>();
        _hookedTypes = [];
        _fsmSnapshots = [];
        foreach (var fsm in _fsms.Host) {
            ProcessHostFsm(fsm);
        }

        // (coop, 0.5) the game's parts that set the copy's place themselves (the Crystal Drifter's sway) are off: its
        // place is the scene host's
        foreach (var mover in Object.Client.GetComponents<MonoBehaviour>()) {
            if (mover != null && CopyMovers.Placed(mover.GetType().Name)) mover.enabled = false;
        }

        // (coop, 0.5) the copy's life is the scene host's: it ignores the game's saved deaths, as a BattleWave's own
        // enemies do (CopySaves)
        var copyHealth = Object.Client.GetComponent<HealthManager>();
        if (copyHealth != null && CopySaves.Ignored()) copyHealth.ignorePersistence = true;
        var hostHealth = Object.Host.GetComponent<HealthManager>();
        if (hostHealth != null && CopySaves.IgnoredInWave(
                Object.Host.TryGetComponent<PersistentBoolItem>(out var item) && item.GetIsSemiPersistent(),
                Object.Host.GetComponentInParent<BattleWave>(true) != null
            )) hostHealth.ignorePersistence = true;

        // (coop, 0.6 enemies A) a lantern's copy saves its break under its lantern's id, so the break is sent (LanternBreaks)
        if (LanternBreaks.KeepsId(Object.Host.name)) {
            var hostItem = Object.Host.GetComponent<PersistentBoolItem>();
            var copyItem = Object.Client.GetComponent<PersistentBoolItem>();
            if (hostItem != null && copyItem != null) copyItem.ItemData.ID = hostItem.ItemData.ID;
        }

        // Remove all components that (re-)activate FSMs
        foreach (var fsmActivator in Object.Client.GetComponents<FSMActivator>()) {
            fsmActivator.StopAllCoroutines();
            UnityEngine.Object.Destroy(fsmActivator);
        }

        foreach (var fsm in _fsms.Client) {
            ProcessClientFsm(fsm);
        }

        _components = new Dictionary<EntityComponentType, EntityComponent>();
        HandleComponents(types);

        // (coop) a corpse that follows the scene host's goes through the thrown component (HealthManagerComponent)
        if (_components.TryGetValue(EntityComponentType.Health, out var health) && health is HealthManagerComponent hm &&
            Thrown is { } thrown) {
            hm.TrackCorpse = corpse => thrown.Track(corpse);
            hm.FollowCorpse = thrown.Follow;
        }

        // (coop) its hurt boxes polled as it dies, before the death is sent (DeathOrder.ShowsLastBox)
        if (health is HealthManagerComponent dying &&
            _components.TryGetValue(EntityComponentType.DamageHero, out var boxes)) {
            dying.PollBoxes = boxes.OnUpdate;
        }

        HandleEnemyDeathEffects();

        _updatableComponents = new List<EntityComponent>();
        foreach (var component in _components.Values) {
            if (component != null &&
                component is not HealthManagerComponent &&
                !_updatableComponents.Contains(component)) {
                _updatableComponents.Add(component);
            }
        }

        if (ReadsSavedDeaths()) KeepSavedDeath(Object.Host);

        foreach (var fsm in new[] { Object.Host, Object.Client }.SelectMany(o => o.GetComponentsInChildren<PlayMakerFSM>(true))) {
            if (fsm.isActiveAndEnabled && NativeStartup.MeasuresFirst(Type, fsm.FsmName, fsm.Fsm.Started)) fsm.Fsm.Start();
        }

        // Pausing here rerolls flock presence and loses the hive's next-frame startup event.
        if (!_uninterruptedStartup) Object.Host.SetActive(false);
        Object.Client.SetActive(false);

        // // Debug code that logs each action's OnEnter method call
        // foreach (var fsm in _fsms.Host) {
        //     foreach (var state in fsm.FsmStates) {
        //         foreach (var action in state.Actions) {
        //             FsmActionHooks.RegisterFsmStateActionType(action.GetType(), stateAction => {
        //                 if (stateAction != action) {
        //                     return;
        //                 }
        //
        //                 Logger.Debug($"Entity ({Id}, {Type}) has host FSM enter action: {state.Name}, {action.GetType()}, {state.Actions.ToList().IndexOf(action)}");
        //             });
        //         }
        //     }
        // }
    }

    /// <summary>
    /// The scene object a client object stands in for, or null for any other object.
    /// </summary>
    public static GameObject? OriginalOf(GameObject copy) => Originals.TryGetValue(copy, out var original) ? original : null;

    /// <summary>(coop, 0.7 looks) The copy made of a scene object, or null.</summary>
    public static GameObject? CopyOf(GameObject original) => Copies.TryGetValue(original, out var copy) ? copy : null;

    /// <summary>(coop, 0.7.4) The number of the entity this original or copy is, the same in every game of the room; -1 for
    /// any other object. BossRule names a kill by it (BodyShare).</summary>
    public static int NumberOf(GameObject enemy) => Numbers.TryGetValue(enemy, out var number) ? (ushort) number : -1;

    /// <summary>
    /// The parent of the given transform; for a client object made at the scene's root, the parent of the scene object
    /// it stands in for, so its FSM's lookups find what the original's would (a boss's stage, for one).
    /// </summary>
    public static Transform? ParentOf(Transform transform) =>
        transform.parent == null && Originals.TryGetValue(transform.gameObject, out var original) && original != null
            ? original.transform.parent
            : transform.parent;

    /// <summary>
    /// Destroy the children of the given game object that are registered entities in the system themselves.
    /// Recursively go through the non-registered children as well.
    /// </summary>
    /// <param name="root">The root game object to start searching for children.</param>
    /// <summary>
    /// The corpses a copy keeps although they match the entity registry by the enemy's own name: their FSM ends the fight
    /// (the Last Judge's JUDGE DEFEATED, Sister Splinter's BOSS DEFEAT), so without them the friend's arena stayed shut;
    /// (coop) or the corpse itself explodes and hurts players near it, with no drops (a Tar Slug's: the friend saw no
    /// explosion and was never hurt by one; 0.3.21, a Rock Roller's, the same). Other kept corpses would run their own
    /// drops and quest pickups in the friend's game too.
    /// </summary>
    private static readonly HashSet<string> KeptCorpses = [
        "Corpse Last Judge", "Corpse Splinter Queen", "Corpse Tar Slug Expl", "Corpse Tar Slug Huge Expl",
        "Corpse Rock Roller"
    ];

    /// <summary>
    /// (coop) Whether a copy keeps a corpse of this name (KeptCorpses).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool KeepsCorpse(string name) =>
        KeptCorpses.Contains(name) || ServitorCorpse.KeepsServitorCorpse(name) || FollowedCorpses.Ends(name);

    private void DestroyManagedChildren(GameObject root) {
        // Only an explicitly allowed corpse of this root (pre-instantiated by EnemyDeathEffects) stays.
        // (coop, 0.7 update) the game's 1.1 build keeps them per corpse style (corpseSets), its default one included
        var corpses = root.GetComponent<EnemyDeathEffects>() is { } effects
            ? effects.corpseSets.Values.SelectMany(set => set.instantiatedCorpses ?? []).ToArray()
            : [];
        Destroy(root);

        void Destroy(GameObject parent) {
            foreach (var child in parent.GetChildren()) {
                if (EntityRegistry.TryGetEntry(child, out _)) {
                    if (!corpses.Contains(child) || !KeepsCorpse(child.name.Replace("(Clone)", "").Trim())) {
                        UnityEngine.Object.Destroy(child);
                    }
                } else {
                    Destroy(child);
                }
            }
        }
    }

    /// <summary>
    /// Processes the given FSM for the host entity by hooking supported FSM actions.
    /// </summary>
    /// <param name="fsm">The Playmaker FSM to process.</param>
    private void ProcessHostFsm(PlayMakerFSM fsm) {
        //Logger.Info($"Processing host FSM: {fsm.Fsm.Name}");

        EntityInitializer.CheckPreProcessFsm(fsm);
        HookHostActions(fsm);

        var snapshot = new FsmSnapshot {
            CurrentState = fsm.ActiveStateName,
            Floats = fsm.FsmVariables.FloatVariables.Select(f => f.Value).ToArray(),
            Ints = fsm.FsmVariables.IntVariables.Select(i => i.Value).ToArray(),
            Bools = fsm.FsmVariables.BoolVariables.Select(b => b.Value).ToArray(),
            Strings = fsm.FsmVariables.StringVariables.Select(s => s.Value).ToArray(),
            Vector2s = fsm.FsmVariables.Vector2Variables.Select(v => v.Value).ToArray(),
            Vector3s = fsm.FsmVariables.Vector3Variables.Select(v => v.Value).ToArray()
        };

        _fsmSnapshots.Add(snapshot);
    }

    /// <summary>
    /// Hooks the supported actions of the given host FSM as it holds them now.
    /// </summary>
    /// <param name="fsm">The Playmaker FSM whose actions to hook.</param>
    private void HookHostActions(PlayMakerFSM fsm) {
        _hookedFsms[fsm] = fsm.Fsm;
        // (coop, 0.7.3) heard by type: an inner script's actions may not be there yet (HookedInner finds them as they run)
        if (fsm.FsmStates.Any(s => InnerSounds.Sends(s.Name))) {
            foreach (var type in new[] { typeof(PlayAudioEvent), typeof(PlayRandomAudioClipTable) }) {
                if (_hookedTypes.Add(type)) FsmActionHooks.RegisterFsmStateActionType(type, OnActionEntered);
            }
        }

        for (var i = 0; i < fsm.FsmStates.Length; i++) {
            var state = fsm.FsmStates[i];
            //var stateName = state.Name;

            for (var j = 0; j < state.Actions.Length; j++) {
                var action = state.Actions[j];
                if (!action.Enabled) {
                    continue;
                }

                if (!EntityFsmActions.SupportedActionTypes.Contains(action.GetType())) {
                    continue;
                }

                if (action.Fsm == null) {
                    //Logger.Error(
                    //    $"FSM in action for state ({i}, {state.Name}), action ({j}, {action.GetType()}) is null"
                    //);
                    continue;
                }

                _hookedActions[action] = new HookedEntityAction {
                    Action = action,
                    FsmIndex = _fsms.Host.IndexOf(fsm),
                    StateIndex = i,
                    ActionIndex = j
                };
                //Logger.Info(
                //    $"Created hooked action: {action.GetType()}, {_fsms.Host.IndexOf(fsm)}, {stateName}, {j}"
                //);

                if (_hookedTypes.Add(action.GetType())) {
                    FsmActionHooks.RegisterFsmStateActionType(action.GetType(), OnActionEntered);
                }
            }
        }
    }

    /// <summary>
    /// Processes the given FSM for the client entity by disabling it.
    /// </summary>
    /// <param name="fsm">The Playmaker FSM to process.</param>
    private void ProcessClientFsm(PlayMakerFSM fsm) {
        //Logger.Info($"Processing client FSM: {fsm.Fsm.Name}");
        var copy = fsm.transform;
        var parent = copy.parent;
        var children = _inBattleWave ? new HashSet<Transform>(copy.GetComponentsInChildren<Transform>(true)) : null;
        EntityInitializer.InitializeFsm(fsm);
        if (ClamWind.Has(Type) && fsm.FsmVariables.FindFsmGameObject(ClamWind.Variable)?.Value is { } wind && wind) {
            // renamed: BossRule ends a shut clam's air by its path, the runner's ten are all "Updraft Region", and here
            // that ended any open clam's
            _wind = wind;
            wind.name += "(Clone)";
        }

        // (coop, 0.5 enemies B) a wave copy's Init does not hang it from its own child, as the game's leaves first
        if (copy.parent != parent && NativeStartup.UndoesWaveHang(_inBattleWave, children?.Contains(copy.parent) == true)) {
            Logger.Info($"(coop) {copy.name}'s init hung it from its own {copy.parent.name}: put back (a wave's Init leaves first)");
            copy.SetParent(parent, true);
        }

        if (CopyLooks.Runs(Type, fsm.FsmName)) return; // (coop, 0.7.3) the Blue Whale's mouth moves on the copy
        fsm.enabled = false;
        _initFsms[fsm] = fsm.Fsm;
    }

    /// <summary>
    /// (coop, 0.7.3) Gives a copy's FSM that its template built anew since its Init was run the objects that Init had found
    /// (TemplateRehook.Restores). Run before anything is played on it, however the copy was woken.
    /// </summary>
    private void KeepFound(PlayMakerFSM fsm) {
        if (!_initFsms.TryGetValue(fsm, out var was) || !TemplateRehook.Needed(was, fsm.Fsm)) return;
        _initFsms[fsm] = fsm.Fsm;
        var kept = 0;
        foreach (var found in was.Variables.GameObjectVariables) {
            var rebuilt = fsm.FsmVariables.FindFsmGameObject(found.Name);
            if (rebuilt == null || !TemplateRehook.Restores(rebuilt.Value ? rebuilt.Value : null,
                    found.Value ? found.Value : null)) continue;
            rebuilt.Value = found.Value;
            kept++;
        }

        Logger.Info($"(coop) {fsm.gameObject.name}'s {fsm.FsmName} was built anew as it woke: {kept} objects given back");
    }

    /// <summary>
    /// Check the host and client objects for components that are supported for networking.
    /// </summary>
    private void HandleComponents(EntityComponentType[] types) {
        //var addedComponentsString = $"Adding components to entity ({Object.Host.name}, {Id}):";

        var hostHealthManager = Object.Host.GetComponent<HealthManager>();
        var clientHealthManager = Object.Client.GetComponent<HealthManager>();
        if (hostHealthManager != null && clientHealthManager != null) {
            var healthManager = new HostClientPair<HealthManager> {
                Host = hostHealthManager,
                Client = clientHealthManager
            };

            var hmComponent = new HealthManagerComponent(
                _netClient,
                Id,
                Object,
                healthManager,
                // (0.5 enemies B) a drifter's copy too keeps the special death its own FSM returns it from
                SpecialDeath.KindFollows(Type) || SpecialDeath.KindRespawns(Type)
            );
            _components[EntityComponentType.Death] = hmComponent;
            if (SpecialDeath.KindFollows(Type)) {
                _followedDeath = clientHealthManager;
                _followedStartHp = clientHealthManager.hp;
            }
            _components[EntityComponentType.Health] = hmComponent;
            _components[EntityComponentType.Invincibility] = hmComponent;
            _components[EntityComponentType.BlockedHit] = hmComponent;
            _components[EntityComponentType.BlackThreadAttack] = hmComponent;
            _components[EntityComponentType.BlackThreadShown] = hmComponent;

            // Check if the object from the health manager is in any of the colosseum trial scenes and remove the
            // geo drops from them if so
            var goScene = hostHealthManager.gameObject.scene.name;
            if (goScene is "Room_Colosseum_Bronze" or "Room_Colosseum_Silver" or "Room_Colosseum_Gold") {
                clientHealthManager.SetGeoSmall(0);
                clientHealthManager.SetGeoMedium(0);
                clientHealthManager.SetGeoLarge(0);
            }

            //addedComponentsString += " Death Health Invincibility";
        }

        var climber = Object.Client.GetComponent<Climber>();
        if (climber != null) {
            _components[EntityComponentType.Climber] = new ClimberComponent(
                _netClient,
                Id,
                Object,
                climber
            );
            _components[EntityComponentType.Rotation] = new RotationComponent(
                _netClient,
                Id,
                Object
            );

            //addedComponentsString += " Climber Rotation";
        }

        var hostCollider = Object.Host.GetComponent<Collider2D>();
        var clientCollider = Object.Client.GetComponent<Collider2D>();
        if (hostCollider != null && clientCollider != null) {
            //Logger.Info($"Adding collider component to entity: {Object.Host.name}");

            var collider = new HostClientPair<Collider2D> {
                Host = hostCollider,
                Client = clientCollider
            };

            _components[EntityComponentType.Collider] = new ColliderComponent(
                _netClient,
                Id,
                Object,
                collider
            );

            //addedComponentsString += " Collider";
        }

        var hostDamageHeroes = Object.Host.GetComponentsInChildren<DamageHero>(true);
        var clientDamageHeroes = Object.Client.GetComponentsInChildren<DamageHero>(true);
        if (hostDamageHeroes.Length > 0 && clientDamageHeroes.Length > 0) {
            // (coop) the clone's paired with the original's by their path under each (DamagePairs), one it lacks left
            // out, so the scene host's damage and on/off reach the right box of the clone
            if (DamagePairs.ByPath()) {
                var clone = clientDamageHeroes;
                var originalPaths = System.Array.ConvertAll(hostDamageHeroes,
                    d => PathUnder(Object.Host.transform, d.transform));
                var clonePaths = System.Array.ConvertAll(clone, d => PathUnder(Object.Client.transform, d.transform));
                var pairs = DamagePairs.Align(originalPaths, clonePaths);
                clientDamageHeroes = System.Array.ConvertAll(pairs, i => i < 0 ? null! : clone[i]);
                if (DamagePairs.Logs) {
                    foreach (var line in DamagePairs.Unmatched(originalPaths, clonePaths, pairs)) {
                        Logger.Info($"(coop) hurt boxes of {Object.Host.name}: {line}");
                    }
                }
            }

            //Logger.Info($"Adding DamageHero component to entity: {Object.Host.name}");

            var damageHeroComponent = new DamageHeroComponent(
                _netClient,
                Id,
                Object,
                hostDamageHeroes,
                clientDamageHeroes
            );
            // (coop, 0.7 hits, NOTES 2068, 2156) the replayed switch-ons of a box object, named in a lost replay's line
            damageHeroComponent.ReplaySources = target => string.Join(" ", _hookedActions.Keys
                .OfType<ActivateGameObject>()
                .Where(activation => activation.activate.Value &&
                                     activation.Fsm.GetOwnerDefaultTarget(activation.gameObject) == target &&
                                     !DamagePairs.UsesNativeActivation(activation.resetOnExit, activation.recursive.Value,
                                         damageHeroComponent.OwnsActivation(target)))
                .Select(activation => $"{activation.Fsm.Name}/{activation.State?.Name}"));
            _components[EntityComponentType.DamageHero] = damageHeroComponent;
            if (HeroHits.Shares(Type)) SharesHeroHits(hostDamageHeroes, clientDamageHeroes);

            //addedComponentsString += " DamageHero";
        }

        var hostSources = Object.Host.GetComponentsInChildren<AudioSource>(true);
        var clientSources = Object.Client.GetComponentsInChildren<AudioSource>(true);
        if (hostSources.Length > 0 && DamagePairs.SoundsByPath()) {
            // (coop) the copy's sound sources paired with the original's by their path under each, as the hurt boxes
            // are: a copy with one more or one fewer (0.3.20's Dock Worker, one more) still follows each loop it has
            var pairs = DamagePairs.Align(
                System.Array.ConvertAll(hostSources, s => PathUnder(Object.Host.transform, s.transform)),
                System.Array.ConvertAll(clientSources, s => PathUnder(Object.Client.transform, s.transform)));
            if (DamagePairs.AnyPaired(pairs)) {
                _components[EntityComponentType.AudioLoop] = new AudioLoopComponent(_netClient, Id, Object,
                    hostSources, DamagePairs.Paired(clientSources, pairs)!);
            }
        } else if (hostSources.Length > 0 && hostSources.Length == clientSources.Length) {
            _components[EntityComponentType.AudioLoop] =
                new AudioLoopComponent(_netClient, Id, Object, hostSources, clientSources);
        }

        var hostMeshRenderer = Object.Host.GetComponent<MeshRenderer>();
        var clientMeshRenderer = Object.Client.GetComponent<MeshRenderer>();
        if (hostMeshRenderer != null && clientMeshRenderer != null) {
            //Logger.Info($"Adding MeshRenderer component to entity: {Object.Host.name}");

            var meshRenderer = new HostClientPair<MeshRenderer> {
                Host = hostMeshRenderer,
                Client = clientMeshRenderer
            };

            _components[EntityComponentType.MeshRenderer] = new MeshRendererComponent(
                _netClient,
                Id,
                Object,
                meshRenderer
            );

            //addedComponentsString += " MeshRenderer";
        }

        if (_nativeFlock) {
            _components[EntityComponentType.Flock] = new FlockComponent(_netClient, Id, Object, () => {
                var clip = _animator.Client.CurrentClip;
                if (clip == null || _animator.Client.GetClipByName(clip.name) is not { } replacement) return;
                _allowClientAnimation = true;
                _animator.Client.PlayFromFrame(clip.name,
                    System.Math.Min(_animator.Client.CurrentFrame, replacement.frames.Length - 1));
            });
        }
        EntityInitializer.RemoveClientTypes(Object.Client, Type);

        // Instantiate all types defined in the entity registry, which are passed to the constructor
        foreach (var type in types) {
            var component = ComponentFactory.InstantiateByType(type, _netClient, Id, Object);
            if (component == null) {
                //Logger.Debug($"Could not instantiate component for type: {type}");
            } else {
                _components[type] = component;
                // (coop, 0.7.1) a child's off leaves its hurt box to the box's own hold (ShortBox.HoldsChildOff)
                if (component is ChildrenActivationComponent children &&
                    _components.TryGetValue(EntityComponentType.DamageHero, out var hurts) && hurts is DamageHeroComponent boxes) {
                    children.HoldsOff = boxes.HoldsChildOff;
                }
            }

            //addedComponentsString += $" {type}";
        }

        // (coop, 0.7 looks, NOTES 2716, 2717) An enemy the game gives a depth of its own sends it
        // (CopyDepth.SendsGameDepth), any other once its states move it nearer or farther (SendsStateDepth)
        if (!_components.ContainsKey(EntityComponentType.ZPosition) && Object.Host != null &&
            (ZPositionComponent.HasOwnDepth(Object.Host) ? CopyDepth.SendsGameDepth() : CopyDepth.SendsStateDepth())) {
            _components[EntityComponentType.ZPosition] = new ZPositionComponent(_netClient, Id, Object, false);
        }

        // (coop, 0.5.1) Lace's tower body keeps the scene host's body box, which her registry entry does not ask for
        // (BodyBox.Added): her CrossSlash turns it off, and her copy's stayed on about 1 s
        if (!_components.ContainsKey(EntityComponentType.BodyBox) && BodyBox.Added(Object.Host.name) &&
            BodyBox.AddsLaceBox()) {
            var box = ComponentFactory.InstantiateByType(EntityComponentType.BodyBox, _netClient, Id, Object);
            if (box != null) {
                _components[EntityComponentType.BodyBox] = box;
            }
        }

        // Silksong's entity registry gives no entity the music component, so a boss's music never reached the other
        // players: an enemy whose FSMs change the music gets it (one per room, as the component is a singleton)
        if (!_components.ContainsKey(EntityComponentType.Music) && ChangesMusic(Object.Host)) {
            var music = ComponentFactory.InstantiateByType(EntityComponentType.Music, _netClient, Id, Object);
            if (music != null) {
                _components[EntityComponentType.Music] = music;
            }
        }

        // What an enemy spawns from the pool, and its stage objects, fly where the scene host's do (see ThrownComponent)
        // (coop, 0.6) and a listed fling (FlungThrows.Has): the Lightbearer only flings, with no pool spawn of its own;
        // (coop, 0.6 enemies B) a Black Thread enemy's too: its attack children's spawns (ThreadAttack.SpawnMarker)
        // (coop, 0.7.4) and any that flings from the pool (ThrownRule)
        if (ThrownComponent.HasStage(DanceDives.StageOf(Object.Host.name, Object.Host.scene.name)) || FlungThrows.DropsFollowed(Object.Host.name) ||
            FlungThrows.Has(Object.Host.name) || FollowedCorpses.NeedsThrown(Object.Host.name) || ThreadAttack.ThrowsByChildren(Object.Host.GetComponent<BlackThreadState>() != null, Object.Host.name) ||
            _fsms.Host.Any(fsm => fsm.FsmStates.Any(state => state.Actions.Any(action => action is SpawnObjectFromGlobalPool or FlingObjectsFromGlobalPool or SpawnRandomObjectsRadialV2)))) {
            _components[EntityComponentType.Thrown] =
                ComponentFactory.InstantiateByType(EntityComponentType.Thrown, _netClient, Id, Object);
        }

        // (coop, 0.7 sounds A, NOTES 2097) An enemy with a body keeps the scene host's body type for a take-over (see
        // BodyTypeComponent)
        if (Object.Host.GetComponent<Rigidbody2D>() != null) {
            _components[EntityComponentType.BodyType] = new BodyTypeComponent(_netClient, Id, Object);
        }

        // (coop, 0.7.1 hits) The Cogwork Dancers' arena beats as the room's does: one of the two carries it
        if (Object.Host.name == DanceDives.Dancer && Object.Host.scene.name == DanceDives.Scene) {
            _components[EntityComponentType.DanceBeat] = new DanceBeatComponent(_netClient, Id, Object);
        }

        // (coop) An enemy whose FSMs change its layer keeps the scene host's for a take-over (see LayerComponent)
        if (_fsms.Host.Any(fsm => fsm.FsmStates.Any(state => state.Actions.Any(action => action is SetLayer)))) {
            _components[EntityComponentType.Layer] = new LayerComponent(_netClient, Id, Object);
        }

        //Logger.Debug(addedComponentsString);
    }

    /// <summary>(coop) A transform's path under root ("" for root itself).</summary>
    private static string PathUnder(Transform root, Transform transform) {
        var path = "";
        for (var t = transform; t != null && t != root; t = t.parent) {
            path = path.Length == 0 ? t.name : $"{t.name}/{path}";
        }

        return path;
    }

    /// <summary>
    /// Whether an FSM on the object starts a music cue or an audio snapshot.
    /// </summary>
    private static bool ChangesMusic(GameObject gameObject) =>
        gameObject.GetComponents<PlayMakerFSM>().Any(fsm => fsm.FsmStates.Any(state =>
            state.Actions.Any(action => action is ApplyMusicCue or TransitionToAudioSnapshot)
        ));

    /// <summary>
    /// Handle specifics for a set of enemies that rely on EnemyDeathEffects for additional enemies.
    /// </summary>
    private void HandleEnemyDeathEffects() {
        // Hollow Knight specific death effects. Commented out since Silksong has different entities.
        /*
        string corpseName;
        switch (Type) {
            case EntityType.Ooma:
                corpseName = "Corpse Jellyfish(Clone)";
                break;
            case EntityType.Flukemon:
                corpseName = "Corpse Flukeman(Clone)";
                break;
            case EntityType.HuskHornhead:
                corpseName = "Zombie Spider 2(Clone)";
                break;
            case EntityType.WanderingHusk:
                corpseName = "Zombie Spider 1(Clone)";
                break;
            case EntityType.DungDefender:
                corpseName = "Corpse Dung Defender(Clone)";
                break;
            case EntityType.BrokenVessel:
                corpseName = "Corpse Infected Knight(Clone)";
                break;
            case EntityType.LostKin:
                corpseName = "Corpse Infected Knight Dream(Clone)";
                break;
            default:
                return;
        }

        Logger.Debug($"Entity ({Id}, {Type}) has corpse that is also enemy, deleting death effects and corpse from client entity");

        var enemyDeathEffects = Object.Client.GetComponent<EnemyDeathEffects>();
        if (enemyDeathEffects == null) {
            Logger.Debug("  EnemyDeathEffects is null, cannot remove");
        }
        UnityEngine.Object.Destroy(enemyDeathEffects);

        var corpse = Object.Client.FindGameObjectInChildren(corpseName);
        if (corpse != null) {
            Logger.Debug($"  Destroying corpse of client object: {corpse.name}");
            UnityEngine.Object.Destroy(corpse);
        } else {
            Logger.Debug("  Could not find corpse of client object");
        }
        */
    }

    /// <summary>
    /// Callback method for entering a hooked FSM action.
    /// </summary>
    /// <param name="self">The FSM action instance that was entered.</param>
    /// <summary>
    /// (coop) An action this entity did not hook, of one of its host FSMs whose Fsm a template's Init replaced after
    /// the hooking: that FSM hooked again, its old actions dropped (TemplateRehook). False for any other action.
    /// </summary>
    private bool Rehooked(FsmStateAction self, out HookedEntityAction hooked) {
        hooked = null!;
        var owner = self.Fsm?.FsmComponent;
        if (owner == null || !_hookedFsms.TryGetValue(owner, out var was) ||
            !TemplateRehook.Needed(was, owner.Fsm) || !TemplateRehook.Rehooks()) {
            return false;
        }

        var index = _fsms.Host.IndexOf(owner);
        foreach (var stale in _hookedActions.Where(p => p.Value.FsmIndex == index).Select(p => p.Key).ToList()) {
            _hookedActions.Remove(stale);
        }

        HookHostActions(owner);
        return _hookedActions.TryGetValue(self, out hooked);
    }

    /// <summary>(coop, 0.7.3) The sounds of the inner scripts that an FSM's states run (InnerSounds), in their order there,
    /// the same in every game.</summary>
    private static List<FsmStateAction> InnerSoundsOf(PlayMakerFSM fsm) => fsm.FsmStates
        .Where(s => InnerSounds.Sends(s.Name)).SelectMany(s => s.Actions).OfType<RunFSM>()
        .Select(run => RunFsmInner?.GetValue(run)).OfType<HutongGames.PlayMaker.Fsm>()
        .SelectMany(inner => inner.States).SelectMany(s => s.Actions)
        .Where(a => a.Enabled && a is PlayAudioEvent or PlayRandomAudioClipTable).ToList();

    /// <summary>(coop, 0.7.3) Whether an action is such a sound of this entity's host FSMs, and where it is sent as.</summary>
    private bool HookedInner(FsmStateAction self, out HookedEntityAction hooked) {
        hooked = null!;
        if (self.Fsm?.Host is not { } outer) return false;
        var index = _fsms.Host.FindIndex(f => f != null && f.Fsm == outer);
        var sound = index < 0 ? -1 : InnerSoundsOf(_fsms.Host[index]).IndexOf(self);
        if (sound < 0) return false;
        hooked = new HookedEntityAction { Action = self, FsmIndex = index, StateIndex = InnerSounds.State, ActionIndex = sound };
        return true;
    }

    /// <summary>(coop, 0.7.2) Whether a Gloom Beast let this Gloomfly out (EntitySpawnRules.LetsFlyOut).</summary>
    internal bool LetOut { get; set; }

    /// <summary>(coop, 0.7.2) The scene host's Gloom Beast is about to count its waiting flies (CountsFlies).</summary>
    internal static event Action<Entity>? BeastCountsFlies;

    internal static string ControlState(GameObject enemy) =>
        FSMUtility.LocateMyFSM(enemy, "Control") is { } control && control != null ? control.ActiveStateName : "";

    /// <summary>
    /// (coop, 0.7.2) The fly this Hatch has just thrown up goes to the other games as a spawn. It is no respawner from here:
    /// dead, it stays dead as a cocoon's does, and its Beast gets a new one (EntityManager.SettleBeastFlies).
    /// </summary>
    private static void LetFlyOut(SendEventByName word) {
        var fly = word.Fsm.GetOwnerDefaultTarget(word.eventTarget.gameObject);
        if (fly == null || ControlState(fly) != "Hatch Out") return;
        FSMUtility.LocateMyFSM(fly, "Control").FsmVariables.FindFsmBool("Respawner").Value = false;
        EntityFsmActions.CallEntitySpawnEvent(new EntitySpawnDetails {
            Type = EntitySpawnType.FsmAction, Action = word, GameObject = fly
        });
    }

    private readonly PlacedOnce _placedOnce = new();

    private void OnActionEntered(FsmStateAction self) {
        if (!_hookedActions.TryGetValue(self, out var hookedEntityAction) && !Rehooked(self, out hookedEntityAction) &&
            !HookedInner(self, out hookedEntityAction)) return;
        if (_isControlled) {
            if (TakeoverStates.ReportsSpawnAtTakeover(_takeoverCreates != null, self is CreateObject)) {
                _takeoverCreates!.Add((CreateObject) self);
            }
            // Uninterrupted native startup can create enemies before the room role is known.
            if (_uninterruptedStartup && !_isSceneHostDetermined && self is CreateObject created) {
                EntityFsmActions.CallEntitySpawnEvent(new EntitySpawnDetails {
                    Type = EntitySpawnType.FsmAction, Action = created, GameObject = created.storeObject.Value
                });
            }
            return;
        }
        // (coop, 0.7.2) a Gloom Beast's flies: one let out goes as a spawn, not as the copied word
        if (self is SendEventByName word && EntitySpawnRules.LetsFlyOut(Type, self.State.Name, word.sendEvent.Value)) {
            LetFlyOut(word);
            return;
        }
        if (self is SetVelocity2d && EntitySpawnRules.CountsFlies(Type, self.State.Name)) BeastCountsFlies?.Invoke(this);
        if (self is ActivateGameObject activation &&
            _components.TryGetValue(EntityComponentType.DamageHero, out var component) &&
            component is DamageHeroComponent damage &&
            DamagePairs.UsesNativeActivation(activation.resetOnExit, activation.recursive.Value,
                damage.OwnsActivation(activation.Fsm.GetOwnerDefaultTarget(activation.gameObject)))) {
            return;
        }
        //
        //Logger.Info(
        //    $"Entity ({Id}, {Type}) hooked action: {self.Fsm.Name}, {self.State.Name}, {self.GetType()} ({hookedEntityAction.FsmIndex}, {hookedEntityAction.StateIndex}, {hookedEntityAction.ActionIndex})"
        //);

        var networkData = new EntityNetworkData {
            Type = EntityComponentType.Fsm
        };

        if (_fsms.Host.Count > 1) {
            networkData.Packet.Write((byte) hookedEntityAction.FsmIndex);
        }

        networkData.Packet.Write((byte) hookedEntityAction.StateIndex);
        networkData.Packet.Write((byte) hookedEntityAction.ActionIndex);

        // Only if the GetNetworkDataFromAction method returns true do we add the entity data
        // for sending
        if (EntityFsmActions.GetNetworkDataFromAction(networkData, self)) {
            // The spawned object's number, so the other games move their copy where this game's goes
            if (self is SpawnObjectFromGlobalPool spawn) {
                networkData.Packet.Write(Thrown?.Track(spawn.storeObject.Value, (byte) hookedEntityAction.FsmIndex,
                    (byte) hookedEntityAction.StateIndex, (byte) hookedEntityAction.ActionIndex) ?? 0);
                // (coop, 0.6 enemies A) a Wisp Flame Lantern's fireball chases the player nearest the lantern (LanternAims)
                if (LanternAims.AimsAtNearest(Object.Host.name)) GamePatcher.AimSpawnAtNearest(Object.Host, spawn.storeObject.Value);
            }

            // (coop) a replayed turn after its boxes' switch of the same step, not before it (TurnBoxes)
            var hasBoxes = _components.TryGetValue(EntityComponentType.DamageHero, out var boxes);
            if (TurnBoxes.SendsFirst(self is SetRotation, hasBoxes)) boxes!.OnUpdate();

            // (coop, 0.7.4) the same object placed again in this frame: only its last place goes (PlacedOnce)
            if (_placedOnce.GoesOver(self is SetPosition2d place ? place.Fsm.GetOwnerDefaultTarget(place.gameObject) : null,
                    Time.frameCount, MonoBehaviourUtil.GathersFrame && FrameSends.Together(), networkData.Packet)) return;

            _netClient.UpdateManager.AddEntityData(Id, networkData);
            // (coop, 0.7 hits, NOTES 2156) a sent switch-on: the box it turned on is marked at the next poll
            if (self is ActivateGameObject { activate.Value: true } sent && hasBoxes && boxes is DamageHeroComponent marks) {
                marks.ReplaySent(sent.Fsm.GetOwnerDefaultTarget(sent.gameObject));
            }
        }
    }

    /// <summary>
    /// Callback method for handling updates.
    /// </summary>
    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    /// <summary>(coop, 0.7 hits) The game's ConstrainPosition components on the copy (CopyClamps.PlacesForPhysics).</summary>
    private ConstrainPosition[] _clamps = [];

    /// <summary>(coop, 0.7 looks) Whether the scene host's body is past its clamp (CopyClamps.HostPast).</summary>
    private bool _hostPastClamp;

    /// <summary>(coop, 0.7 looks) Whether a clamped copy's own body box was on at the last look (BoxCameOn).</summary>
    private bool _clampedBoxOn;

    /// <summary>
    /// (coop, 0.7 looks, NOTES 2787) Whether a clamped copy's own body box came on since the last look: the scene host's
    /// body is then taken as inside its clamp until a place past it arrives. The box's word came up to two updates before
    /// the Phantom's first place inside it.
    /// </summary>
    private bool BoxCameOn() {
        // looked up each time: the Phantom's copy has another box than when the entity was made
        var on = Object.Client != null && Object.Client.TryGetComponent<Collider2D>(out var box) && box.enabled;
        var came = on && !_clampedBoxOn;
        _clampedBoxOn = on;
        if (came) _hostPastClamp = false;
        return came;
    }

    /// <summary>(coop, 0.7 looks, NOTES 2787) The copy's place moved inside its clamps (CopyClamps.Placed).</summary>
    private void HoldInsideClamps(PredictiveInterpolation interpolation) {
        if (interpolation.LastPlaced is not { } at) return;
        var held = at;
        foreach (var clamp in _clamps) {
            if (clamp == null || !clamp.enabled) continue;
            held.x = CopyClamps.Placed(held.x, clamp.constrainX, clamp.xMin, clamp.xMax, _hostPastClamp);
            held.y = CopyClamps.Placed(held.y, clamp.constrainY, clamp.yMin, clamp.yMax, _hostPastClamp);
        }

        if (held != at) interpolation.PlaceAt(held);
    }

    /// <summary>
    /// (coop, 0.7 hits) Before a physics step: a copy whose enabled ConstrainPosition moved it after SSMP placed it gets
    /// that place back, so its colliders step where the scene host's body does; LateUpdate clamps it again for drawing.
    /// </summary>
    private void OnFixedUpdate() {
        if (Object.Client == null || !Object.Client.TryGetComponent<PredictiveInterpolation>(out var interpolation)) return;
        if (BoxCameOn()) HoldInsideClamps(interpolation);  // (coop, 0.7 looks) since this frame's placing
        if (interpolation.LastPlaced is not { } placed) return;

        var clamped = false;
        foreach (var clamp in _clamps) {
            if (clamp != null && clamp.enabled) {
                clamped = true;
                break;
            }
        }

        var transform = Object.Client.transform;
        if (CopyClamps.PlacesForPhysics(clamped, transform.position != placed)) transform.position = placed;
    }

    private void OnUpdate() {
        if (_followedDeath != null) FollowsDeathThenHide();
        if (Object.Host == null) {
            // (coop, 0.5.1 enemies A) not while this game leaves its room (LeaveWindow)
            if (_lastIsActive && LeaveWindow.SendsInactive()) {
                // If the host object was active, but now it null (or destroyed in Unity), we can send
                // to the server that the entity can be regarded as inactive
                //Logger.Info(
                //    Object.Client == null
                //        ? $"Entity ({Id}, {Type}) host and client object is null (or destroyed) and was active"
                //        : $"Entity '{Object.Client.name}' host object is null (or destroyed) and was active"
                //);

                _lastIsActive = false;

                SendActive(false);
            }

            FliesOn();
            return;
        }

        if (_uninterruptedStartup && !_isSceneHostDetermined) return;
        var hostObjectActive = Object.Host.activeSelf;

        if (_isControlled) {
            // (coop, 0.7 looks) its FSMs held off from its first controlled update (the second game in gets no InitializeClient)
            HoldFsms();
            if (hostObjectActive) {
                if (!_isSceneHostDetermined) {
                    //Logger.Info(
                    //    $"Entity '{Object.Host.name}' host object became active, but scene host is not determined yet, re-disabling for now"
                    //);
                    _originalIsActive = true;
                } else {
                    //Logger.Info($"Entity '{Object.Host.name}' host object became active, re-disabling");
                }

                Object.Host.SetActive(false);
            }

            // Unity's name allocates: read only while the log is on
            if (Object.Client != null && TurnLog.Names.Length > 0 && TurnLog.Logs(Object.Client.name)) {
                TurnedElsewhere(Object.Client.transform.localScale.x, "by its frame");
                if (_components.TryGetValue(EntityComponentType.DamageHero, out var logged) &&
                    logged is DamageHeroComponent loggedBoxes) loggedBoxes.LogBoxes();
            }

            if (Object.Client != null &&
                Object.Client.TryGetComponent<PredictiveInterpolation>(out var interpolation)) {
                interpolation.AdaptToRTT(_netClient.UpdateManager.AverageRtt);
                interpolation.ManualUpdate(Time.deltaTime);
                if (_clamps.Length > 0) {
                    BoxCameOn();
                    HoldInsideClamps(interpolation);
                }
            }

            // The hidden host object stands where its client object is, so the scene's objects that track it (a
            // boss's stage spotlights) see the enemy where the players do; and faces as it does, so those that read its
            // facing by name (the Coral King's spears) read the copy's (coop, 0.6; HiddenFacing)
            if (Object.Client != null) {
                if (_hasParent) {
                    Object.Host.transform.localPosition = Object.Client.transform.localPosition;
                } else {
                    Object.Host.transform.position = Object.Client.transform.position;
                }

                var hiddenScale = Object.Host.transform.localScale;
                var turnedX = HiddenFacing.TurnedX(
                    Object.Client.transform.lossyScale.x, Object.Host.transform.lossyScale.x, hiddenScale.x
                );
                if (turnedX != hiddenScale.x) {
                    hiddenScale.x = turnedX;
                    Object.Host.transform.localScale = hiddenScale;
                }
            }

            return;
        }

        foreach (var entityComponent in _updatableComponents) {
            entityComponent.OnUpdate();
        }

        SendPlaceAndScale();

        // (coop, 0.5 enemies A) the place sent again once the enemy stood still: the last update may have been lost
        if (PlaceResend.Due((long) ((Time.unscaledTime - _placeSentAt) * 1000f), ref _placeResends)) {
            _netClient.UpdateManager.UpdateEntityPosition(Id, new Math_Vector2(_lastPosition.x, _lastPosition.y));
        }

        var newActive = _hasParent ? Object.Host.activeSelf : Object.Host.activeInHierarchy;
        // (coop, 0.5.1 enemies A) an "inactive" stays home while this game leaves its room (LeaveWindow)
        if (newActive != _lastIsActive && !newActive && !LeaveWindow.SendsInactive()) {
            if (!_leaveMuteLogged) {
                _leaveMuteLogged = true;
                Logger.Info($"Entity {Id} ({Type}, '{Object.Host.name}'): inactive kept home while leaving the room");
            }
        } else if (newActive != _lastIsActive) {
            _lastIsActive = newActive;

            //Logger.Info($"Entity '{Object.Host.name}' changed active: {newActive}");

            var before = _activeSent;
            SendActive(newActive);
            if (!TurnOrder.SendsInOrder() && before is { } stamp) {
                _lateActive = !newActive;
                _lateStamp = stamp;
                _lateActiveAt = Time.unscaledTime + LateActiveS;
            }
        }

        if (_lateActive is { } late && Time.unscaledTime >= _lateActiveAt) {
            _lateActive = null;
            Logger.Info($"Entity {Id} ('{Object.Host.name}'): (coop) active {late} sent again late (stale_turn)");
            _netClient.UpdateManager.UpdateEntityIsActive(Id, late, _lateStamp);
        }

        // Sync Host FSM states and variables.
        // To avoid garbage collection pressure, we first check for changes using simple, direct loops
        // (avoiding generic methods with delegates/closures) and only retrieve/populate EntityHostFsmData from the pool if a change is detected.
        // (coop, 0.4) whole: every state and variable once, for an entity registered after its FSM ran (SendsFsmWhole)
        var whole = _sendsWhole;
        _sendsWhole = false;
        for (byte fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            var fsm = _fsms.Host[fsmIndex];
            var snapshot = _fsmSnapshots[fsmIndex];

            var lastStateName = snapshot.CurrentState;
            var hasStateChange = fsm.ActiveStateName != lastStateName || whole && !string.IsNullOrEmpty(fsm.ActiveStateName);

            var hasFloatsChange = false;
            for (byte i = 0; i < fsm.FsmVariables.FloatVariables.Length; i++) {
                if (fsm.FsmVariables.FloatVariables[i].Value != snapshot.Floats[i]) {
                    hasFloatsChange = true;
                    break;
                }
            }

            var hasIntsChange = false;
            for (byte i = 0; i < fsm.FsmVariables.IntVariables.Length; i++) {
                if (fsm.FsmVariables.IntVariables[i].Value != snapshot.Ints[i]) {
                    hasIntsChange = true;
                    break;
                }
            }

            var hasBoolsChange = false;
            for (byte i = 0; i < fsm.FsmVariables.BoolVariables.Length; i++) {
                if (fsm.FsmVariables.BoolVariables[i].Value != snapshot.Bools[i]) {
                    hasBoolsChange = true;
                    break;
                }
            }

            var hasStringsChange = false;
            for (byte i = 0; i < fsm.FsmVariables.StringVariables.Length; i++) {
                if (snapshot.Strings[i] != null && fsm.FsmVariables.StringVariables[i].Value != snapshot.Strings[i]) {
                    hasStringsChange = true;
                    break;
                }
            }

            var hasVector2SChange = false;
            for (byte i = 0; i < fsm.FsmVariables.Vector2Variables.Length; i++) {
                if (fsm.FsmVariables.Vector2Variables[i].Value != snapshot.Vector2s[i]) {
                    hasVector2SChange = true;
                    break;
                }
            }

            var hasVector3SChange = false;
            for (byte i = 0; i < fsm.FsmVariables.Vector3Variables.Length; i++) {
                if (fsm.FsmVariables.Vector3Variables[i].Value != snapshot.Vector3s[i]) {
                    hasVector3SChange = true;
                    break;
                }
            }

            if (whole) {
                hasFloatsChange = fsm.FsmVariables.FloatVariables.Length > 0;
                hasIntsChange = fsm.FsmVariables.IntVariables.Length > 0;
                hasBoolsChange = fsm.FsmVariables.BoolVariables.Length > 0;
                hasStringsChange = fsm.FsmVariables.StringVariables.Length > 0;
                hasVector2SChange = fsm.FsmVariables.Vector2Variables.Length > 0;
                hasVector3SChange = fsm.FsmVariables.Vector3Variables.Length > 0;
            }

            if (hasStateChange || hasFloatsChange || hasIntsChange || hasBoolsChange || hasStringsChange ||
                hasVector2SChange || hasVector3SChange) {
                var data = ObjectPool<EntityHostFsmData>.Get();

                if (hasStateChange) {
                    snapshot.CurrentState = fsm.ActiveStateName;
                    data.Types.Add(EntityHostFsmData.Type.State);
                    data.CurrentState = (byte) Array.IndexOf(fsm.FsmStates, fsm.Fsm.ActiveState);
                }

                if (hasFloatsChange) {
                    data.Types.Add(EntityHostFsmData.Type.Floats);
                    for (byte i = 0; i < fsm.FsmVariables.FloatVariables.Length; i++) {
                        var val = fsm.FsmVariables.FloatVariables[i].Value;
                        if (whole || val != snapshot.Floats[i]) {
                            snapshot.Floats[i] = val;
                            data.Floats[i] = val;
                        }
                    }
                }

                if (hasIntsChange) {
                    data.Types.Add(EntityHostFsmData.Type.Ints);
                    for (byte i = 0; i < fsm.FsmVariables.IntVariables.Length; i++) {
                        var val = fsm.FsmVariables.IntVariables[i].Value;
                        if (whole || val != snapshot.Ints[i]) {
                            snapshot.Ints[i] = val;
                            data.Ints[i] = val;
                        }
                    }
                }

                if (hasBoolsChange) {
                    data.Types.Add(EntityHostFsmData.Type.Bools);
                    for (byte i = 0; i < fsm.FsmVariables.BoolVariables.Length; i++) {
                        var val = fsm.FsmVariables.BoolVariables[i].Value;
                        if (whole || val != snapshot.Bools[i]) {
                            snapshot.Bools[i] = val;
                            data.Bools[i] = val;
                        }
                    }
                }

                if (hasStringsChange) {
                    data.Types.Add(EntityHostFsmData.Type.Strings);
                    for (byte i = 0; i < fsm.FsmVariables.StringVariables.Length; i++) {
                        var val = fsm.FsmVariables.StringVariables[i].Value;
                        if (whole ? val != null : snapshot.Strings[i] != null && val != snapshot.Strings[i]) {
                            snapshot.Strings[i] = val;
                            data.Strings[i] = val;
                        }
                    }
                }

                if (hasVector2SChange) {
                    data.Types.Add(EntityHostFsmData.Type.Vector2s);
                    for (byte i = 0; i < fsm.FsmVariables.Vector2Variables.Length; i++) {
                        var val = fsm.FsmVariables.Vector2Variables[i].Value;
                        if (whole || val != snapshot.Vector2s[i]) {
                            snapshot.Vector2s[i] = val;
                            data.Vec2s[i] = (Math_Vector2) val;
                        }
                    }
                }

                if (hasVector3SChange) {
                    data.Types.Add(EntityHostFsmData.Type.Vector3s);
                    for (byte i = 0; i < fsm.FsmVariables.Vector3Variables.Length; i++) {
                        var val = fsm.FsmVariables.Vector3Variables[i].Value;
                        if (whole || val != snapshot.Vector3s[i]) {
                            snapshot.Vector3s[i] = val;
                            data.Vec3s[i] = (SSMP.Math.Vector3) val;
                        }
                    }
                }

                _netClient.UpdateManager.AddEntityHostFsmData(Id, fsmIndex, data);
                ObjectPool<EntityHostFsmData>.Return(data);
            }
        }
    }

    /// <summary>Sends the place and the scale of the scene host's enemy if they changed since the last send.</summary>
    private void SendPlaceAndScale() {
        var transform = Object.Host.transform;

        // (coop, 0.7.1) with its hurt boxes too, so one packet takes both or neither (ScaleRefresh.Goes); the frame's
        // end call (a Dancer's clip) sends it again unchanged, which TurnRepeats counts once
        var boxesSent = _components.TryGetValue(EntityComponentType.DamageHero, out var hurts) &&
                        hurts is DamageHeroComponent hurt && hurt.SentOnFrame == Time.frameCount;
        var refreshScale = ScaleRefresh.Goes(Time.unscaledTime, _lastScaleRefresh, boxesSent);
        if (transform.hasChanged || refreshScale) {
            var newPosition = _hasParent ? transform.localPosition : transform.position;
            if (newPosition != _lastPosition) {
                _lastPosition = newPosition;

                _netClient.UpdateManager.UpdateEntityPosition(
                    Id,
                    new Math_Vector2(newPosition.x, newPosition.y)
                );
                _placeSentAt = Time.unscaledTime;
                _placeResends = 0;
            }

            var newScale = _hasParent ? transform.localScale : transform.lossyScale;
            if (newScale != _lastScale || refreshScale) {
                // Complete values survive a missed earlier size or turn, and later changes in the same packet.
                var scaleData = new EntityUpdate.ScaleData {
                    origin = true,
                    x = true, y = true, z = true,
                    xScale = newScale.x, yScale = newScale.y, zScale = newScale.z
                };
                _netClient.UpdateManager.UpdateEntityScale(Id, scaleData);
                if (TurnLog.Names.Length > 0 && TurnLog.Logs(Object.Host.name)) {
                    TurnLog.Add(TurnLogNow(), FormattableString.Invariant(
                        $"{Object.Host.name} sent x {newScale.x} (refresh {refreshScale}, with boxes {boxesSent}), frame {Time.frameCount}"
                    ));
                }
                _lastScale = newScale;
                if (refreshScale) _lastScaleRefresh = Time.unscaledTime;
            }

            transform.hasChanged = false;
        }
    }

    private bool _clipThisFrame;

    /// <summary>
    /// (coop, 0.7.1 hits) At the end of a frame in which a Cogwork Dancer's clip started: her place and her turn of that
    /// frame go with it. They were sent by the next frame's update, and a packet that left in between showed the clip
    /// first, up to 0.08 s before the turn (CopyLandings.SendsWithClip).
    /// </summary>
    private void OnFrameEnding() {
        if (!_clipThisFrame) return;
        _clipThisFrame = false;
        if (_isControlled || Object.Host == null) return;
        SendPlaceAndScale();
    }

    /// <summary>
    /// Callback method for when the sprite animator plays an animation.
    /// </summary>
    /// <param name="orig">The original method.</param>
    /// <param name="self">The sprite animator instance.</param>
    /// <param name="clip">The animation clip that was played.</param>
    /// <param name="clipStartTime">The start time of the animation clip.</param>
    /// <param name="overrideFps">The FPS override for the clip.</param>
    private void OnAnimationPlayed(
        Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float, float> orig,
        tk2dSpriteAnimator self,
        tk2dSpriteAnimationClip clip,
        float clipStartTime,
        float overrideFps
    ) {
        if (self == _animator.Client) {
            if (!_allowClientAnimation && !CopyRunsOwnCatch()) {  // (coop, 0.7.4) its own catch's clips are its own
                //Logger.Info($"Entity '{Object.Client.name}' client animator tried playing animation");
            } else {
                // Logger.Info($"Entity '{_object.Client.name}' client animator was allowed to play animation");

                orig(self, clip, clipStartTime, overrideFps);

                _allowClientAnimation = false;
            }

            return;
        }

        orig(self, clip, clipStartTime, overrideFps);

        if (self != _animator.Host || PlaysNoClip(clip)) {
            return;
        }

        if (_isControlled) {
            return;
        }

        // (coop) its walker's alert just played, which no copy's walker plays (StartleSound)
        if (PlaysStartleSound() && self.GetComponent<WalkerV2>() is var walker && walker != null &&
            StartleSound.Sends(clip.name, walker.StartleAnim)) {
            _netClient.UpdateManager.AddEntityData(Id, new EntityNetworkData { Type = EntityComponentType.Startle });
        }

        if (!_animationClipNameIds.TryGetValue(clip.name, out var animationId)) {
            //Logger.Warn($"Entity '{Object.Client.name}' played unknown animation: {clip.name}");
            return;
        }

        //Logger.Info($"Entity '{Object.Host.name}' sends animation: {clip.name}, {animationId}, {clip.wrapMode}");
        SendAnimation(animationId, (byte) clip.wrapMode);
        _clipThisFrame = true;
    }

    /// <summary>
    /// (coop, 0.5.1) A clip its library doesn't have: Tk2dPlayAnimation plays null, tk2d plays nothing and the state's
    /// next actions run. Coral_24's hiding Coral Spike Goomba plays "Fall", which its library lacks, then sets its gravity
    /// and sends its crust wall BREAK; reading the clip's name here threw and stopped the rest of Fall in the scene host's
    /// game, so the wall never broke and the goomba stayed in it in every game (the game alone: it falls and walks).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool PlaysNoClip(tk2dSpriteAnimationClip? clip) => clip is null;

    /// <summary>
    /// Callback method for when a game object is recycled. Used to prevent client objects from being recycled, which
    /// shouldn't happen because they are instantiated manually instead of from a pool.
    /// </summary>
    private void ObjectPoolOnRecycleGameObject(Action<GameObject> orig, GameObject obj) {
        if (obj == Object.Client) {
            //Logger.Debug($"Client object of entity: {Id}, {Type} tried to be recycled");
            return;
        }

        orig(obj);
    }

    /// <summary>
    /// Callback method for when the 'active' of the host game object is changed. Used to update whether the host
    /// game object should return to what active state after the scene host is determined.
    /// </summary>
    private void OnDoActivateGameObject(
        Action<ActivateGameObject> orig,
        ActivateGameObject self
    ) {
        // If the game object in the action is not our host game object, we skip it
        if (self.Fsm.GetOwnerDefaultTarget(self.gameObject) != Object.Host || Object.Host == null) {
            orig(self);
            return;
        }

        // If the host client is determined already we skip (although this hook should have been deregistered
        if (_isSceneHostDetermined) {
            orig(self);
            return;
        }

        //Logger.Debug(
        //    $"Entity '{Object.Host.name}' tried changing active of host object, while host is not determined yet, updating original active to: {self.activate.Value}"
        //);

        // Update the original active value to whatever this action will set
        // Also, we do not let this action execute any further since we do not want it to modify our host object
        // before the scene host is determined
        _originalIsActive = self.activate.Value;
        FinishHeld(self);
    }

    /// <summary>
    /// A held <see cref="ActivateGameObject"/> still finishes (unless it runs every frame), or the state that ran it
    /// never ends: the Dock Foremen's arena switches the Thrower off at its start-up, and on a first visit (no event to
    /// move it on, only the state's end) it stayed in Init, so their fight never came.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static void FinishHeld(ActivateGameObject action) {
        if (!action.everyFrame) {
            action.Finish();
        }
    }

    /// <summary>
    /// Initializes the entity when the client user is the scene host.
    /// </summary>
    public void InitializeHost(uint sceneHostEpoch = 0) {
        FreeFsms();
        LetGoBones();
        ResetChildAnimation(sceneHostEpoch);
        _activeStamp.Hosts(sceneHostEpoch);
        if (!_uninterruptedStartup) {
            Object.Host.SetActive(_originalIsActive);
            SetsUpItems(Object.Host);
        }

        // Also update the last active variable to account for this potential change
        // Otherwise we might trigger the update sending of activity twice
        _lastIsActive = _hasParent ? Object.Host.activeSelf : Object.Host.activeInHierarchy;

        //Logger.Info(
        //    $"Initializing entity '{Object.Host.name}' with active: {_originalIsActive}, sending active: {_lastIsActive}"
        //);

        SendActive(_lastIsActive);
        ActiveUnknown = false;

        _isControlled = false;
        _isSceneHostDetermined = true;

        foreach (var component in _components.Values) {
            component.IsControlled = false;
            component.InitializeHost(sceneHostEpoch);
        }

        SendsCurrentClip();

        // Deregister the hook for updating the active value of the host object
        _activateGameObjectHook?.Dispose();
        _activateGameObjectHook = null;
        Forget(HeldHosts, Object.Host);
    }

    /// <summary>
    /// (coop, 0.6) The scene host's enemy is turned off as its room loads, before its Start, and back on here: each of its
    /// PersistentItems subscribed its ResetState as it came on (OnEnable) but sets up its item data only in Start, the
    /// next frame. A bench rest in that frame (a hosted continue at Bone_04's bench) threw PersistentItem.ResetState's
    /// NullReferenceException, and the game skipped the other items' resets and the scene's (World A's
    /// probe_bench_reset_alone; old_save_check --from 0.5.1 --act2). ItemData's getter runs the game's own EnsureSetup,
    /// what Start would. The same in the other games, where each copy comes on (UpdateIsActive): a friend that joined
    /// at the bench turned the copies on as it entered the host's room and its own respawn's reset came in that frame
    /// (World A's old_save_check, the friend's log, after the first fix); and where a takeover turns the original back
    /// on (MakeHost). Not inlined: the twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SetsUpItems(GameObject entity) {
        foreach (var item in entity.GetComponentsInChildren<PersistentBoolItem>(true)) _ = item.ItemData;
        foreach (var item in entity.GetComponentsInChildren<PersistentIntItem>(true)) _ = item.ItemData;
    }

    /// <summary>
    /// (coop, 0.7.1) The death this game's save holds, kept on the original before it is switched off: its Start, which
    /// reads it, never runs while a copy stands in for it (SaveSyncRules.KeepsSavedDeath). Only its saved value: loading
    /// it here would drop its quest item a second time (PersistentEnemyItemDrop).
    /// </summary>
    private static void KeepSavedDeath(GameObject original) {
        if (SceneData.instance == null || !original.TryGetComponent<PersistentBoolItem>(out var item)) return;
        var data = item.ItemData;
        var saved = SceneData.instance.PersistentBools.TryGetValue(data.SceneName, data.ID, out var stored) ? stored.Value : (bool?) null;
        var key = new PersistentItemKey { Id = data.ID, SceneName = data.SceneName };
        if (SaveSyncRules.KeepsSavedDeath(saved, original.GetComponent<HealthManager>() != null,
                SaveDataMapping.Instance.BlackThreadRolls?.Contains(key) ?? false)) item.SetValueOverride(true);
    }

    /// <summary>Not inlined: killed_stays_dead's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ReadsSavedDeaths() => true;

    /// <summary>
    /// (coop) The clip the scene host's animator already plays as this game takes the entity, sent as its animation, so
    /// the server keeps it for the other games' copies: a clip started before the entity was registered (a Swamp
    /// Barnacle's Idle as its room loads) was never sent, and the copies played no clip and showed their sprite's
    /// default frame (Aqueduct_08's barnacle closed in the host's game and open in the friend's). Not inlined:
    /// barnacle_state's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SendsCurrentClip() {
        var clip = _animator.Host != null ? _animator.Host.CurrentClip : null;
        if (clip == null || !_animationClipNameIds.TryGetValue(clip.name, out var animationId)) return;
        SendAnimation(animationId, (byte) clip.wrapMode);
    }

    private void SendAnimation(byte animationId, byte wrapMode) {
        if (!EntityParenting.SendsChildAnimationReliably(_hasParent)) {
            // (coop, 0.7) numbered on the child path's counter, so its repeats (AnimationRepeats) play once
            _netClient.UpdateManager.UpdateEntityAnimation(Id, animationId, wrapMode, _childAnimationEpoch,
                ++_childAnimationOrder);
            return;
        }

        // Parent FSM clips and child motion share one ordered path, so an old Idle cannot replace a newer turn.
        var data = new EntityNetworkData { Type = EntityComponentType.ChildAnimation };
        data.Packet.Write(_childAnimationEpoch);
        data.Packet.Write(++_childAnimationOrder);
        data.Packet.Write(animationId);
        data.Packet.Write(wrapMode);
        _netClient.UpdateManager.AddEntityData(Id, data);
    }

    private void ResetChildAnimation(uint epoch) {
        _childAnimationEpoch = epoch;
        _childAnimationOrder = 0;
        _lastChildAnimationOrder = -1;
    }

    /// <summary>
    /// (coop, 0.7 looks) Holds the hidden original's FSM components off (HiddenFsms), once: woken by its room, it runs
    /// none of its state's actions in the frame before Update hides it again. Turning a component off runs the OnDisable
    /// that hiding the object already ran.
    /// </summary>
    private void HoldFsms() {
        if (_heldFsms != null || !HiddenFsms.Holds(_uninterruptedStartup, _isSceneHostDetermined) || Object.Host == null) return;
        _heldFsms = _fsms.Host.Select(fsm => fsm != null && fsm.enabled).ToArray();
        foreach (var fsm in _fsms.Host) {
            if (fsm == null) continue;
            fsm.enabled = false;
            // the Fourth Chorus: her SongGolem cue is found in her FSM's OnEnable, which a held FSM never runs
            if (HiddenFsms.ReadsMusic(true)) MusicComponent.Resolve(fsm);
        }
    }

    /// <summary>(coop, 0.7 looks) Gives the held FSM components back as they were.</summary>
    private void FreeFsms() {
        if (_heldFsms == null) return;
        for (var i = 0; i < _fsms.Host.Count && i < _heldFsms.Length; i++) {
            if (_fsms.Host[i] != null) _fsms.Host[i].enabled = _heldFsms[i];
        }

        _heldFsms = null;
    }

    /// <summary>
    /// Initializes the entity when the client user is a scene client. Only sets a variable to indicate the scene
    /// host has been determined.
    /// </summary>
    public void InitializeClient(uint sceneHostEpoch = 0) {
        ResetChildAnimation(sceneHostEpoch);
        _isSceneHostDetermined = true;
        if (_uninterruptedStartup) Object.Host.SetActive(false);
        HoldFsms();

        // Deregister the hook for updating the active value of the host object
        _activateGameObjectHook?.Dispose();
        _activateGameObjectHook = null;
        Forget(HeldHosts, Object.Host);

        foreach (var component in _components.Values) {
            component.InitializeClient(sceneHostEpoch);
        }
    }

    private static readonly FieldInfo PreMadePrefab =
        typeof(PreInstantiateGameObject).GetField("prefab", BindingFlags.NonPublic | BindingFlags.Instance)!;

    /// <summary>
    /// (coop, 0.3.23) A copy is made with Instantiate, so its corpse's PreInstantiateGameObject made the copy its own
    /// Shellwood Gnat, or makes one when the corpse first wakes. When the copy died, its corpse let that gnat out, unshared:
    /// the following game flew its own gnats beside the copies of the room runner's (gnat_ids: Shellwood_01's 6 of its own
    /// to the host's 6). The copy's pre-made objects go and its prefab is cleared, so the corpse finds none; the runner's
    /// gnat, an entity, is the one shown.
    /// </summary>
    private static void DropPreMade(GameObject copy) {
        if (!DropsCopiesPreMade()) return;
        foreach (var pre in copy.GetComponentsInChildren<PreInstantiateGameObject>(true)) {
            PreMadePrefab.SetValue(pre, null);
            if (pre.InstantiatedGameObject) UnityEngine.Object.Destroy(pre.InstantiatedGameObject);
        }
    }

    /// <summary>(coop) Not inlined: gnat_ids' twin skips it, which gives false (a copy keeps its own pre-made gnat).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool DropsCopiesPreMade() => true;

    /// <summary>Whether a copy whose original is gone is hidden at a takeover. Not inlined: host_takeover's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool HidesGoneOriginals() => true;

    /// <summary>
    /// Makes the entity a host entity if the client user became the scene host.
    /// </summary>
    public void MakeHost(uint sceneHostEpoch) {
        // (coop, 0.7 looks) given back while the original is still hidden, so the takeover goes on as before
        FreeFsms();
        LetGoBones();
        ResetChildAnimation(sceneHostEpoch);
        _activeStamp.Hosts(sceneHostEpoch);
        //Logger.Info($"Making entity ({Id}, {Type}) a host entity");

        // If the client object is null, we don't have to care about doing anything for the host object anymore
        if (Object.Client == null) {
            if (Object.Host != null) {
                Object.Host.SetActive(false);
            }

            _isControlled = false;

            foreach (var component in _components.Values) {
                component.IsControlled = false;
                component.InitializeHost(sceneHostEpoch);
            }

            //Logger.Debug("  Client object null, enabling host object and returning");
            return;
        }

        // (coop) The original is gone here (its own room destroyed it while this game followed): this game has nothing
        // to drive, so its copy is hidden rather than left frozen; its MakeHost threw on Object.Host.transform and
        // stopped the whole takeover (the final plan2, 2026-11-05: Tut_03 after the host left, NOTES 347)
        if (Object.Host == null && HidesGoneOriginals()) {
            Logger.Info($"Entity {Id} ({Type}, '{Object.Client.name}'): its original is gone at the takeover; its copy hidden");
            Object.Client.SetActive(false);
            _isControlled = false;
            foreach (var component in _components.Values) {
                component.IsControlled = false;
            }

            return;
        }

        // (0.7.4) Its end went on with the player who ran it (the Widow, into her memory): nothing here wakes or shows it
        if (_fsmSnapshots.Any(s => TakeoverStates.WentWithItsRunner(Type, s.CurrentState))) {
            Logger.Info($"(coop) takeover of {Object.Host.name}: its end went on with its runner; it stays off");
            Object.Host.SetActive(false);
            Object.Client.SetActive(false);
            _isControlled = false;
            foreach (var component in _components.Values) {
                component.IsControlled = false;
            }

            return;
        }

        // (coop, 0.4) The enemy's own start-up (its FSMs' init states) runs where the room placed it, as it did in the
        // runner's game, before the original goes to the copy's place: a Mitefly's Init frees its Patrol and Start
        // points where it stands, and run after the move it freed them up to 5 units off. One taken over near the top
        // of its patrol chased a point inside the ceiling and stood still against it (Greymoor_16, the takeover pass)
        var initedAtSpawn = !_hasParent && TakeoverStates.InitsAtSpawn();
        if (initedAtSpawn) {
            Object.Host.transform.position = _spawnPosition;
            foreach (var fsm in _fsms.Host) {
                EntityInitializer.ReplayInit(fsm);
            }
        }

        if (_hasParent) {
            //Logger.Debug("  Entity has parent, only setting local transform");

            Object.Host.transform.localPosition = _lastPosition = Object.Client.transform.localPosition;
            Object.Host.transform.localScale = _lastScale = Object.Client.transform.localScale;
        } else {
            //Logger.Debug("  Entity has no parent, calculating transform");

            // (coop, 0.7.3) A pirate hangs itself from its arena's wave as it jumps out of its hammock, and that SetParent
            // was copied: its original goes there now, and the copy, hidden below, leaves. The arena counts its waves'
            // children, so a copy left there kept the wave from ending, its player shut in (Bay_Fort_04, NOTES 3663)
            if (Object.Client.transform.parent is { } wave && wave.GetComponent<BattleWave>() != null) {
                Logger.Info($"(coop) takeover of {Object.Host.name}: into {wave.name} in its copy's place");
                Object.Host.transform.SetParent(wave, true);
                Object.Client.transform.SetParent(null, true);
            }

            if (TakeoverStates.PlacesByWorld()) {
                // (coop, 0.4) the copy may have been moved under a parent (TakeoverStates.PlacesByWorld)
                Object.Host.transform.position = Object.Client.transform.position;
                _lastPosition = Object.Host.transform.position;
            } else {
                var clientPos = Object.Client.transform.localPosition;
                var parentPos = Vector3.zero;
                if (Object.Host.transform.parent != null) {
                    parentPos = Object.Host.transform.parent.position;
                }

                var newPosX = clientPos.x - parentPos.x;
                var newPosY = clientPos.y - parentPos.y;
                var newPosZ = clientPos.z - parentPos.z;

                Object.Host.transform.localPosition = _lastPosition = new Vector3(newPosX, newPosY, newPosZ);
            }

            // Since the scale of the client object is the entire scale we have and the host object scale can be in a
            // hierarchy, we need to calculate what the new local scale of the host will be to match the client scale
            var clientScale = Object.Client.transform.localScale;
            var hostLocalScale = Object.Host.transform.localScale;
            var hostLossyScale = Object.Host.transform.lossyScale;

            var newScaleX = hostLocalScale.x == 0 || hostLossyScale.x == 0
                ? 0f
                : clientScale.x / (hostLossyScale.x / hostLocalScale.x);
            var newScaleY = hostLocalScale.y == 0 || hostLossyScale.y == 0
                ? 0f
                : clientScale.y / (hostLossyScale.y / hostLocalScale.y);
            var newScaleZ = hostLocalScale.z == 0 || hostLossyScale.z == 0
                ? 0f
                : clientScale.z / (hostLossyScale.z / hostLocalScale.z);

            Object.Host.transform.localScale = _lastScale = new Vector3(newScaleX, newScaleY, newScaleZ);
        }

        // Make sure that the sprite animator doesn't play the default clip after enabling the object
        if (_animator.Host != null) {
            _animator.Host.playAutomatically = false;
        }

        // (coop, 0.7.1 hits, K5) a Jailer holding the leaving player lets go: its Stomp Land below, its parts, body, special
        // death and clip its own rather than the catch's (TakeoverStates.AfterCatch)
        var letGo = false;
        for (var i = 0; i < _fsms.Host.Count; i++) {
            var control = _fsms.Host[i];
            if (TakeoverStates.AfterCatch(_fsmSnapshots[i].CurrentState ?? "",
                    name => control.GetStateOrNull(name) != null) is not { } after) continue;
            Logger.Info($"(coop) takeover of a catch {Object.Host.name}: {_fsmSnapshots[i].CurrentState} -> {after}");
            _fsmSnapshots[i].CurrentState = after;
            letGo = true;
        }
        if (letGo && _components.TryGetValue(EntityComponentType.Death, out var caught)) {
            ((HealthManagerComponent) caught).LetCatchGo();
        }

        // (coop, 0.7.1 hits) an FSM the last scene host never ran starts over by the game's own enable below, as one
        // with no saved state does (TakeoverStates.StartsOver)
        for (var i = 0; i < _fsms.Host.Count; i++) {
            var fsm = _fsms.Host[i];
            if (_fsmSnapshots[i].StateSent || string.IsNullOrEmpty(_fsmSnapshots[i].CurrentState)) continue;
            var over = fsm.Fsm.RestartOnEnable && !Object.Host.activeSelf &&
                       TakeoverStates.StartsOver(_fsmSnapshots[i].CurrentState, fsm.Fsm.StartState);
            Logger.Debug($"(coop) takeover of {Object.Host.name}'s {fsm.FsmName}: no state was ever sent, its own is " +
                         $"{_fsmSnapshots[i].CurrentState}, now '{fsm.ActiveStateName}' (stopped {fsm.Fsm.Finished}, " +
                         $"restarts {fsm.Fsm.RestartOnEnable}); starts over: {over}");
            if (over) _fsmSnapshots[i].CurrentState = "";
        }

        //.Debug("  Restoring FSM variables from snapshots");

        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            var fsm = _fsms.Host[fsmIndex];

            //Logger.Debug($"    Restoring variables for FSM: {fsm.Fsm.Name}");

            // Force initialize the host FSM, since it might have been disabled before initializing
            if (!initedAtSpawn) EntityInitializer.ReplayInit(fsm);

            var snapshot = _fsmSnapshots[fsmIndex];

            for (var i = 0; i < snapshot.Floats.Length; i++) {
                fsm.FsmVariables.FloatVariables[i].Value = snapshot.Floats[i];
            }

            for (var i = 0; i < snapshot.Ints.Length; i++) {
                fsm.FsmVariables.IntVariables[i].Value = snapshot.Ints[i];
            }

            for (var i = 0; i < snapshot.Bools.Length; i++) {
                fsm.FsmVariables.BoolVariables[i].Value = snapshot.Bools[i];
            }

            for (var i = 0; i < snapshot.Strings.Length; i++) {
                fsm.FsmVariables.StringVariables[i].Value = snapshot.Strings[i];
            }

            for (var i = 0; i < snapshot.Vector2s.Length; i++) {
                fsm.FsmVariables.Vector2Variables[i].Value = snapshot.Vector2s[i];
            }

            for (var i = 0; i < snapshot.Vector3s.Length; i++) {
                fsm.FsmVariables.Vector3Variables[i].Value = snapshot.Vector3s[i];
            }

            // (coop, 0.5) a GameObject variable is not carried: a Fly Spike's Destination as its Pick Destination sets it
            if (TakeoverStates.DestinationFrom(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name),
                    fsm.FsmVariables.GetFsmBool("Returning")?.Value ?? false) is { } from &&
                fsm.FsmVariables.GetFsmGameObject("Destination") is { Value: null } destination) {
                destination.Value = fsm.FsmVariables.GetFsmGameObject(from)?.Value;
            }

            // (coop, 0.7.1 looks) Current Target, set once as an enemy begins (TakeoverStates.TargetFrom)
            if (fsm.FsmVariables.GetFsmGameObject("Current Target") is { Value: null } target) {
                var custom = fsm.FsmVariables.GetFsmGameObject("Custom Target")?.Value;
                var sources = fsm.FsmStates.SelectMany(state => state.Actions).OfType<SetGameObject>()
                    .Where(set => set.variable?.Name == target.Name && set.gameObject != null)
                    .Select(set => set.gameObject.Name).ToList();
                target.Value = TakeoverStates.TargetFrom(sources, custom != null) switch {
                    "Custom Target" => custom,
                    "Hero" => HeroController.SilentInstance?.gameObject,
                    _ => null
                };
            }

            // (coop, 0.7.4) Garmond's Target in his spar, set once as it begins (TakeoverStates.SparsHero)
            if (TakeoverStates.SparsHero(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name),
                    fsm.FsmVariables.GetFsmBool("Hero Battle")?.Value ?? false, snapshot.CurrentState ?? "") &&
                fsm.FsmVariables.GetFsmGameObject("Target") is { } foe) {
                foe.Value = HeroController.SilentInstance?.gameObject;
            }

            // (coop, 0.7.1 looks) Signis's Boss Scene, by which his death ends his fight (TakeoverStates.FindsBossScene)
            if (TakeoverStates.FindsBossScene(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name)) &&
                fsm.FsmVariables.GetFsmGameObject("Boss Scene") is { Value: null } bossScene) {
                bossScene.Value = Object.Host.transform.parent?.gameObject;
            }

            // (coop, 0.7.1 hits) a Farmer Wisp's Wisp Fireball Master, by its own look-up: State's FindNamedChild of its
            // Parent, the child named as the variable (TakeoverStates.FindsFireballMaster)
            if (TakeoverStates.FindsFireballMaster(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name)) &&
                fsm.FsmVariables.GetFsmGameObject("Wisp Fireball Master") is { Value: null } master &&
                Object.Host.transform.parent is { } farm) {
                master.Value = farm.Find(master.Name)?.gameObject;
                if (fsm.FsmVariables.GetFsmGameObject("Parent") is { Value: null } parent) parent.Value = farm.gameObject;
                Logger.Info($"(coop) takeover of {Object.Host.name}: its Wisp Fireball Master {(master.Value != null ? "found" : "not found")} under {farm.name}");
            }

            // (coop, 0.7.1 hits) the Fourth Chorus's head's Self, Waist and Golem, by its own State 1: its owner, its
            // grandparent, and that one's grandparent (TakeoverStates.FindsGolem)
            if (TakeoverStates.FindsGolem(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name)) &&
                fsm.FsmVariables.GetFsmGameObject("Golem") is { Value: null } golem) {
                var waist = Object.Host.transform.parent?.parent;
                fsm.FsmVariables.GetFsmGameObject("Self").Value = Object.Host;
                fsm.FsmVariables.GetFsmGameObject("Waist").Value = waist?.gameObject;
                golem.Value = waist?.parent?.parent?.gameObject;
                Logger.Info($"(coop) takeover of {Object.Host.name}: its Golem {(golem.Value != null ? golem.Value.name : "not found")}");
            }

            // (coop, 0.7.1 hits) an Aspid Collector's Next Point: its route's nearest point (TakeoverStates.NearestPoint)
            if (TakeoverStates.FindsRoutePoint(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name)) &&
                fsm.FsmVariables.GetFsmGameObject("Next Point") is { Value: null } nextPoint &&
                fsm.FsmVariables.GetFsmArray("Route Points") is { } route) {
                var here = Object.Host.transform.position;
                var points = route.Values.Select(v => v is GameObject { } point && point != null
                    ? ((float x, float y)?) (point.transform.position.x, point.transform.position.y)
                    : null).ToList();
                if (TakeoverStates.NearestPoint(points, here.x, here.y) is { } nearest) {
                    nextPoint.Value = (GameObject) route.Values[nearest];
                }
                Logger.Info($"(coop) takeover of {Object.Host.name}: its Next Point {(nextPoint.Value != null ? nextPoint.Value.name : "not found")}");
            }

            // (coop, 0.7.1 hits) a Swamp Mosquito's Home Marker, where it began or its node (TakeoverStates.HomeOf), and its
            // Idle Point, which it darts toward, where it is now, as its Start Idle puts it
            if (TakeoverStates.MakesHome(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name)) &&
                fsm.FsmVariables.GetFsmGameObject("Home Marker") is { Value: null } homeMarker) {
                var node = fsm.FsmVariables.GetFsmVector2("Spawn Point")?.Value ?? Vector2.zero;
                var (homeX, homeY) = TakeoverStates.HomeOf((_spawnPosition.x, _spawnPosition.y), (node.x, node.y));
                homeMarker.Value = new GameObject("EmptyObjectFromNull") { transform = { position = new Vector3(homeX, homeY) } };
                var idlePoint = fsm.FsmVariables.GetFsmGameObject("Idle Point")?.Value;
                Logger.Info($"(coop) takeover of {Object.Host.name} at {Object.Host.transform.position}: its Home Marker made at ({homeX:F1}, {homeY:F1}), its Idle Point was at {(idlePoint != null ? idlePoint.transform.position : null)}");
                if (idlePoint != null) {
                    idlePoint.transform.SetParent(null);
                    idlePoint.transform.position = Object.Host.transform.position;
                }
            }

            // (coop, 0.7.1 hits) a Lightbearer's Scrollkeeper and its point: the room's nearest follow point and its
            // keeper, which gets this Lightbearer back if it has none (TakeoverStates.FindsKeeper)
            if (TakeoverStates.FindsKeeper(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name)) &&
                fsm.FsmVariables.GetFsmGameObject("Scrollkeeper") is { Value: null } keeper) {
                var follows = Object.Host.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true))
                    .Where(k => k.FsmName == "Control" && TakeoverStates.BaseName(k.gameObject.name) == "Scrollkeeper")
                    .SelectMany(k => k.transform.Cast<Transform>()
                        .Where(child => child.name is "Follow Point Read" or "Follow Point Grab")
                        .Select(child => (keeper: k, point: child)))
                    .ToList();
                var here = Object.Host.transform.position;
                if (TakeoverStates.NearestPoint(follows.Select(f => ((float x, float y)?) (f.point.position.x,
                        f.point.position.y)).ToList(), here.x, here.y) is { } nearest) {
                    keeper.Value = follows[nearest].keeper.gameObject;
                    fsm.FsmVariables.GetFsmGameObject("Scrollkeeper Point").Value = follows[nearest].point.gameObject;
                    if (follows[nearest].keeper.FsmVariables.GetFsmGameObject("Lightbearer") is { Value: null } own) {
                        own.Value = Object.Host;
                    }
                }
                Logger.Info($"(coop) takeover of {Object.Host.name}: its Scrollkeeper {(keeper.Value != null ? keeper.Value.name : "not found")}");
            }

            // (coop, 0.6 enemies A) a GameObject variable a GetChildNum picks: the child at the carried index
            // (TakeoverStates.ChildPick; Clover_18's Dragonfly Large's Next Node)
            foreach (var pick in fsm.FsmStates.SelectMany(state => state.Actions).OfType<GetChildNum>()) {
                if (pick.store is not { UseVariable: true } stored ||
                    fsm.FsmVariables.GetFsmGameObject(stored.Name) is not { Value: null } store) continue;
                var parent = fsm.Fsm.GetOwnerDefaultTarget(pick.gameObject);
                var index = pick.childIndex.UseVariable
                    ? fsm.FsmVariables.GetFsmInt(pick.childIndex.Name)?.Value
                    : pick.childIndex.Value;
                if (parent != null && index is { } i &&
                    TakeoverStates.ChildPick(i, parent.transform.childCount) is { } picked) {
                    store.Value = parent.transform.GetChild(picked).gameObject;
                }
            }
        }

        // We need to set the isKinematic property of rigid bodies to ensure physics work again after enabling
        // the host object. In Hornet 1 this is necessary because another state sets this property normally in the
        // fight. See the "Wake" or "Refight Ready" state of the "Control" FSM on Hornet 1.
        // For the Mantis Lord and City Elevator entity, this should never be disabled, since they are always kinematic.
        // (coop) Kinematic instead for an original with gravity and no solid collider: hidden for its wave with its
        // collider off, made dynamic it fell through the floor (TakeoverBodies)
        // (coop, 0.3.23) Set before the states are entered, so a state that sets the body has the last word: Coral_02's
        // hanging Blade Spider, held kinematic by its Ambush Ready, was made dynamic after it and fell (TakeoverStates)
        void SetBody() {
            var rigidBody = Object.Host.GetComponent<Rigidbody2D>();
            if (rigidBody != null) {
                var before = rigidBody.bodyType;
                // (coop, 0.7) a sprite's body box made before the body is decided (TakeoverBodies.BuildsSpriteBoxFirst).
                // tk2d makes it only on a frame that defines a box (tk2dBaseSprite.UpdateCollider), and the hidden
                // original's frame defines none (the first build, adf5fd3: "built none"), so it takes the frame the
                // players see (the copy's) when that is a box frame, else a box frame of its own clips; its animator's
                // next frame sizes the box or turns it off, as the lead's game does
                var built = "";
                if (Object.Host.TryGetComponent(out tk2dSprite sprite) &&
                    TakeoverBodies.BuildsSpriteBoxFirst(Object.Host.GetComponent<Collider2D>() != null, true)) {
                    var from = "none";
                    if (Object.Client != null && Object.Client.TryGetComponent(out tk2dSprite shown) &&
                        IsBoxFrame(shown.Collection, shown.spriteId)) {
                        sprite.SetSprite(shown.Collection, shown.spriteId);
                        from = "the copy's frame";
                    } else if (FirstBoxFrame(Object.Host.GetComponent<tk2dSpriteAnimator>()) is { } frame) {
                        sprite.SetSprite(frame.spriteCollection, frame.spriteId);
                        from = "a box frame of its clips";
                    }

                    if (from != "none") sprite.ForceBuild();
                    built = Object.Host.GetComponent<BoxCollider2D>() is { } box
                        ? $", built its sprite's box from {from} (enabled {box.enabled}, trigger {box.isTrigger}, size {box.size})"
                        : $", built none (no box frame: {from})";
                }

                //Logger.Debug("  Resetting isKinematic of Rigidbody to ensure physics work for host object");
                rigidBody.isKinematic = !TakeoverBodies.MakesDynamic(
                    Object.Host.GetComponents<Collider2D>().Any(collider => collider.enabled && !collider.isTrigger),
                    rigidBody.gravityScale != 0f
                );
                // (coop, 0.4) kinematic as the runner's earlier states left it (TakeoverBodies.HeldByWayIn)
                if (ByWayIn(TakeoverBodies.HeldByWayIn)) {
                    rigidBody.isKinematic = true;
                // (coop, 0.4) dynamic as they left it, when an active solid on a child holds it up: a sprung Mite Trap
                // lies on its child Phys (TakeoverBodies.ReleasedByWayIn)
                } else if (rigidBody.isKinematic && HasChildSolid(rigidBody) && ByWayIn(TakeoverBodies.ReleasedByWayIn)) {
                    rigidBody.isKinematic = false;
                }

                // (coop, 0.7 sounds A, NOTES 2097) the lead's body type, when one came, over today's rules above: the
                // Conchflies' Driller A, kinematic in the lead's game, was made dynamic and pushed onto a ledge by the walls
                // it sat against (TakeoverBodies.BodyAtTakeover)
                var held = _components.TryGetValue(EntityComponentType.BodyType, out var bodyType)
                    ? (BodyTypeComponent) bodyType : null;
                var lead = held?.LeadBody;
                // (NOTES 2153) and its gravity: Moorwing's root fell at g0.35 in the lead's game, floated at g0 here
                var ownGravity = rigidBody.gravityScale;
                rigidBody.gravityScale = TakeoverBodies.GravityAtTakeover(held?.LeadGravity, ownGravity);
                if (!rigidBody.gravityScale.Equals(ownGravity)) {
                    Logger.Info($"(coop) takeover gravity {Object.Host.name}: the lead's {rigidBody.gravityScale}, its own {ownGravity}");
                }
                var todays = (TakeoverBodies.BodyKind) rigidBody.bodyType;
                rigidBody.bodyType = (RigidbodyType2D) TakeoverBodies.BodyAtTakeover(lead, todays);
                if (lead == null) {
                    Logger.Info($"(coop) takeover body type {Object.Host.name}: no body type had come from the lead; " +
                                $"today's rules made it {todays}");
                } else if (lead != todays) {
                    Logger.Info($"(coop) takeover body type {Object.Host.name}: the lead's {lead}, " +
                                $"today's rules gave {todays}; now {rigidBody.bodyType}");
                }

                // (coop, 0.7.1 hits, K5) its Catch Land held it kinematic, and no state after puts that back (a Swamp
                // Barnacle is always kinematic: it hangs from the ceiling)
                if (letGo && Type != EntityType.Barnak) rigidBody.bodyType = RigidbodyType2D.Dynamic;

                // (coop, 0.7) one line per taken-over original with gravity: what decided its body (named the Phantom's)
                if (rigidBody.gravityScale != 0f) {
                    Logger.Info($"(coop) takeover body {Object.Host.name}: gravity {rigidBody.gravityScale}{built}, " +
                                $"colliders [{string.Join(", ", Object.Host.GetComponents<Collider2D>().Select(c => $"{c.GetType().Name} enabled {c.enabled} trigger {c.isTrigger}"))}], " +
                                $"{before} -> {rigidBody.bodyType}");
                }
            }
        }

        // a frame whose definition gives the sprite a 2D box (tk2dBaseSprite.UpdateCollider makes one only then)
        static bool IsBoxFrame(tk2dSpriteCollectionData collection, int id) {
            var defs = collection != null ? collection.inst.spriteDefinitions : null;
            return defs != null && id >= 0 && id < defs.Length &&
                   defs[id].colliderType == tk2dSpriteDefinition.ColliderType.Box &&
                   defs[id].physicsEngine == tk2dSpriteDefinition.PhysicsEngine.Physics2D;
        }

        // the first box frame of the animator's clips, its current clip first
        static tk2dSpriteAnimationFrame FirstBoxFrame(tk2dSpriteAnimator animator) =>
            animator == null || animator.Library == null || animator.Library.clips == null
                ? null
                : animator.Library.clips.Where(clip => clip != null && clip.frames != null)
                    .OrderByDescending(clip => clip == animator.CurrentClip)
                    .SelectMany(clip => clip.frames)
                    .FirstOrDefault(frame => frame != null && IsBoxFrame(frame.spriteCollection, frame.spriteId));

        bool ByWayIn(Func<string, string, IReadOnlyCollection<string>, IReadOnlyDictionary<string, TakeoverBodies.State>,
            bool> rule) =>
            _fsms.Host.Where((_, i) => !string.IsNullOrEmpty(_fsmSnapshots[i].CurrentState)).Any(fsm =>
                rule(_fsmSnapshots[_fsms.Host.IndexOf(fsm)].CurrentState, fsm.Fsm.StartState,
                    fsm.FsmGlobalTransitions.Select(t => t.ToState).ToArray(), KinematicGraph(fsm)));

        // a child's enabled solid collider, switched on up to the root (the original may itself be off), on this body
        bool HasChildSolid(Rigidbody2D body) =>
            Object.Host.GetComponentsInChildren<Collider2D>(true).Any(c => c.gameObject != Object.Host && c.enabled &&
                !c.isTrigger && c.GetComponentInParent<Rigidbody2D>(true) == body && OnUpToRoot(c.transform));

        bool OnUpToRoot(Transform t) {
            for (; t != null && t != Object.Host.transform; t = t.parent) {
                if (!t.gameObject.activeSelf) return false;
            }
            return true;
        }

        // (coop, 0.7) the scene host's last special death, which its copy carries (TakeoverBodies.SpecialDeathAfter)
        if (!letGo && Object.Client != null && Object.Client.TryGetComponent(out HealthManager copyHealth) &&
            Object.Host.TryGetComponent(out HealthManager health) && health.hasSpecialDeath != copyHealth.hasSpecialDeath) {
            var was = health.hasSpecialDeath;
            health.hasSpecialDeath = TakeoverBodies.SpecialDeathAfter(was, copyHealth.hasSpecialDeath);
            Logger.Info($"(coop) takeover special death {Object.Host.name}: {was} -> {health.hasSpecialDeath} (the copy's)");
        }

        // (coop, 0.7 sounds B, NOTES 2153) the original's children as its copy has them (TakeoverStates.ChildrenFromCopy),
        // before the body (a child's solid can hold it up) and before the states, so a state entered next has the last word
        if (!letGo && TakeoverStates.TakesCopysChildren()) TakeCopysChildren();

        void TakeCopysChildren() {
            // (the project on Hits' hold) a copy's box held apart from the scene host's state counts as that state
            var held = new Dictionary<GameObject, bool>();
            if (_components.TryGetValue(EntityComponentType.DamageHero, out var damage) && damage is DamageHeroComponent boxes) {
                foreach (var (box, lead) in boxes.HeldBoxes()) held[box] = lead;
            }
            var heldPaths = new HashSet<string>(Object.Client.GetComponentsInChildren<Transform>(true)
                .Where(t => held.ContainsKey(t.gameObject)).Select(t => PathUnder(t, Object.Client.transform)));
            var original = Object.Host.GetComponentsInChildren<Transform>(true).Where(t => t != Object.Host.transform).ToArray();
            var copy = Object.Client.GetComponentsInChildren<Transform>(true).Where(t => t != Object.Client.transform).ToArray();
            var to = TakeoverStates.ChildrenFromCopy(
                original.Select(t => PathUnder(t, Object.Host.transform)).ToArray(),
                original.Select(t => t.gameObject.activeSelf).ToArray(),
                copy.Select(t => PathUnder(t, Object.Client.transform)).ToArray(),
                copy.Select(t => TakeoverStates.CopyShows(t.gameObject.activeSelf,
                    held.TryGetValue(t.gameObject, out var lead) ? lead : null)).ToArray());
            var set = new List<string>();
            for (var i = 0; i < original.Length; i++) {
                if (to[i] is not { } on) continue;
                original[i].gameObject.SetActive(on);
                var path = PathUnder(original[i], Object.Host.transform);
                set.Add($"{path} {(on ? "on" : "off")}{(heldPaths.Contains(path) ? " (held: the scene host's)" : "")}");
            }

            if (set.Count > 0) {
                Logger.Info($"(coop) takeover children {Object.Host.name}: {set.Count} as the copy's: {string.Join(", ", set.Take(12))}");
            }
        }

        static string PathUnder(Transform t, Transform root) {
            var path = t.name;
            for (var p = t.parent; p != null && p != root; p = p.parent) path = $"{p.name}/{path}";
            return path;
        }

        var bodyFirst = TakeoverStates.SetsBodyFirst();
        if (bodyFirst) SetBody();

        // (coop, 0.7.1 hits, K5) its Death gives the caught hero control back while this is set
        foreach (var fsm in _fsms.Host) {
            if (!letGo) break;
            foreach (var name in new[] { "Catching Hero", "Grabbing Hero" }) {  // a Jailer's, a Clam Goomba's
                if (fsm.FsmVariables.FindFsmBool(name) is { } catching) catching.Value = false;
            }
        }

        //Logger.Debug("  Restoring FSM states from snapshots");

        // (coop) what SSMP's copy showed of the objects the enemy throws goes to the room's own first, so each state
        // entered next acts on them as it did in the scene host's game: handed over after, the Last Judge's censer, out
        // in the last update, was shown again after her Censer Slam had put it away, and hung at her throw point
        Thrown?.HandsOver();

        // (coop, 0.7.4) before the original's states are entered: what a copy's action shares with it (a sound's source, an
        // object of the room) ends, then starts again with the original's own
        EntityFsmActions.EndCopyActions(Object.Client, takenOver: true);

        var restartOnEnable = _fsms.Host.Select(fsm => fsm.Fsm.RestartOnEnable).ToArray();
        List<int>? enterAgain = null;
        _takeoverCreates = [];
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            var fsm = _fsms.Host[fsmIndex];
            var snapshot = _fsmSnapshots[fsmIndex];

            if (string.IsNullOrEmpty(snapshot.CurrentState)) {
                //.Debug("Not setting FSM state, because current state is empty");
                continue;
            }

            // (coop, 0.7.1 looks) the flies this takeover's Init made in a Gloomfly's cocoon (TakeoverStates.FliesOf)
            var flies = TakeoverStates.FliesOf(fsm.FsmName, TakeoverStates.BaseName(Object.Host.name), snapshot.CurrentState);
            if (flies != TakeoverStates.CocoonFlies.NotOne) {
                foreach (var made in fsm.FsmStates.SelectMany(s => s.Actions).OfType<CreateObject>()) {
                    if (flies == TakeoverStates.CocoonFlies.Report) _takeoverCreates.Add(made);
                    else if (made.storeObject.Value is { } fly && fly != null) {
                        made.storeObject.Value = null;
                        UnityEngine.Object.Destroy(fly);
                    }
                }
            }

            var state = fsm.GetStateOrNull(snapshot.CurrentState);
            if (state == null) {
                //Logger.Debug($"  Not setting FSM state, because state '{snapshot.CurrentState}' was not found");
                continue;
            }

            //Logger.Debug($"  Setting FSM state: {snapshot.CurrentState}");

            // The state the host's game was in, with all its actions: the move starts again from where the enemy is.
            // Entering it with only its continuous actions left a boss frozen there, because the one-time actions
            // that start a move (a charge's speed, the flags its end checks) never ran on the hidden original.
            // An action that needs the enemy's own start-up (Awake) throws while the original is still inactive, as
            // a crawler's StartCrawler does, and stopped the take-over of this enemy and every one after it; that
            // state is entered again once the original is active
            // (coop, 0.3.23) A coroutine an entered action starts is refused while the original is inactive, with a
            // logged error and no exception: Coral_02's Pilgrim BellThrower's Patrol walk, so it stood still. That
            // state is entered again too (TakeoverStates)
            var refused = false;
            void Refused(string message, string _, LogType type) =>
                refused |= type == LogType.Error && TakeoverStates.RefusedCoroutine(message);
            Application.logMessageReceived += Refused;
            try {
                fsm.SetState(snapshot.CurrentState);
            } catch (Exception e) {
                Logger.Debug($"Entering {snapshot.CurrentState} of {Object.Host.name} while inactive threw: {e.Message}");
                (enterAgain ??= []).Add(fsmIndex);
            } finally {
                Application.logMessageReceived -= Refused;
            }

            if (refused && TakeoverStates.EntersRefusedAgain() && enterAgain?.Contains(fsmIndex) != true) {
                Logger.Debug($"Entering {snapshot.CurrentState} of {Object.Host.name} while inactive refused a coroutine");
                (enterAgain ??= []).Add(fsmIndex);
            }

            // Enabling the host object below would otherwise reset the FSM to its start state (OnEnable with
            // RestartOnEnable) and re-enter the state with all actions (PlayMakerFSM.Start when not Started),
            // replaying boss intros mid-fight
            fsm.Fsm.RestartOnEnable = false;
            fsm.Fsm.Started = true;
        }

        if (!bodyFirst) SetBody();

        _isControlled = false;

        // (coop, 0.7.1 hits) what the entered states made, now reported as this game's own spawns
        var creates = _takeoverCreates;
        _takeoverCreates = null;
        foreach (var created in creates ?? []) {
            if (created.storeObject.Value is not { } made || made == null) continue;
            Logger.Info($"(coop) takeover of {Object.Host.name}: {created.State.Name} made {made.name}, reported as a spawn");
            EntityFsmActions.CallEntitySpawnEvent(new EntitySpawnDetails {
                Type = EntitySpawnType.FsmAction, Action = created, GameObject = made
            });
        }

        foreach (var component in _components.Values) {
            component.IsControlled = false;
        }

        if (_animator.Client != null && !letGo) {
            var currentClip = _animator.Client.CurrentClip;
            if (currentClip != null) {
                var clientAnimation = currentClip.name;
                var wrapMode = currentClip.wrapMode;

                //Logger.Debug($"  Animator and current clip present, updating animation: {clientAnimation}, {wrapMode}");

                // (coop, 0.4) a play-once clip goes on from the copy's frame, so its event frames still come
                // (TakeoverStates.PlayOnFrame)
                // (0.7 sounds A, NOTES 2064, 2080) a taken-over state that leaves on its clip's events is logged beside the
                // copy's clip (ClipLine): fix-p1-31's Driller A stood in Air Antic1 D (Drill Antic's event its one way out)
                var waitsOnClip = WaitsOnClipEvents();
                var copyFrame = _animator.Client.CurrentFrame;
                var copyPlaying = _animator.Client.Playing;
                // (0.7 sounds A, NOTES 2080) and a loop-section clip in a state that waits on its events, from frame 0 there:
                // started at its loop, an event before the loop never comes (TakeoverStates.PlaysFromFrame)
                var loopSection = wrapMode == tk2dSpriteAnimationClip.WrapMode.LoopSection &&
                                  TakeoverStates.LoopSectionsFromStart();
                if (TakeoverStates.PlaysFromFrame(
                        wrapMode is tk2dSpriteAnimationClip.WrapMode.Once or tk2dSpriteAnimationClip.WrapMode.Single,
                        loopSection, waitsOnClip) &&
                    TakeoverStates.PlaysOnFromCopy() && _animator.Host.GetClipByName(clientAnimation) is { } hostClip) {
                    _animator.Host.PlayFromFrame(clientAnimation, TakeoverStates.PlayOnFrame(_animator.Client.Playing,
                        _animator.Client.CurrentFrame, hostClip.frames.Length, WaitsOnClipEvents()));
                } else {
                    LateUpdateAnimation(_animator.Host, clientAnimation, wrapMode);
                }
                if (waitsOnClip) ClipLine(clientAnimation, wrapMode, copyFrame, copyPlaying);
                // (0.7 sounds A, NOTES 2146) else marked: a later state that asks for this clip while it still plays
                // replays it from frame 0 (TakenClips)
                else TakenClips.Mark(_animator.Host, clientAnimation);
            }
        }

        // (coop, 0.4) drawn as its copy was: the init states can hide it (TakeoverStates.Drawn); a state entered again
        // below has the last word
        if (_components.TryGetValue(EntityComponentType.MeshRenderer, out var drawn) &&
            drawn is MeshRendererComponent drawnMesh) drawnMesh.DrawAsCopy();

        var parentOff = Object.Host.transform.parent is { } ownParent && !ownParent.gameObject.activeInHierarchy;
        var ownUnderOff = TakeoverStates.OwnUnderOffParent(Object.Client.activeSelf, parentOff, _hasParent, _inBattleWave);
        var clientActive = ownUnderOff
            ? _originalIsActive
            : TakeoverStates.ActiveAtTakeover(Object.Client.activeSelf, _originalIsActive, ActiveUnknown);
        if (ownUnderOff && clientActive) {
            Logger.Debug($"(coop) takeover of {Object.Host.name}: its parent is off, on as its scene has it");
        }
        if (clientActive != Object.Client.activeSelf) {
            Logger.Debug($"(coop) takeover of {Object.Host.name}: no active state was ever sent, its own is {clientActive}");
        }

        ActiveUnknown = false;
        var flockClip = _animator.Client?.CurrentClip?.name ?? "Idle";
        Object.Client.SetActive(false);
        if (Flock is { } flock) flock.ActivateHost(clientActive, flockClip);
        else Object.Host.SetActive(clientActive);
        SetsUpItems(Object.Host);

        // (coop, 0.4) A crawler as the runner's StartCrawler left it, now that its Awake has run (TakeoverCrawlers):
        // its body before the states that threw are entered again (a StopCrawler among them resets its hold), and its
        // walk after
        var crawler = TakeoverCrawlers.StartsCrawlers() && Object.Host.activeInHierarchy
            ? Object.Host.GetComponent<Crawler>()
            : null;
        var crawlStates = crawler == null
            ? []
            : Enumerable.Range(0, _fsms.Host.Count)
                .Where(i => !string.IsNullOrEmpty(_fsmSnapshots[i].CurrentState))
                .Select(i => (state: _fsmSnapshots[i].CurrentState, graph: CrawlGraph(_fsms.Host[i])))
                .ToList();
        if (crawlStates.Any(c => TakeoverCrawlers.SetUp(c.state, c.graph))) {
            SetUpCrawler(crawler!, crawlStates.Select(c => TakeoverCrawlers.SpeedAt(c.state, c.graph))
                .FirstOrDefault(speed => speed != null));
        }

        // (coop, 0.7.4) not one still off under its parent: its Awake has not run, so it only throws again. It goes on from
        // that state once it comes on (Cog_09's Song Automaton 01 (3), NOTES 4155)
        foreach (var fsmIndex in Object.Host.activeInHierarchy ? enterAgain ?? [] : []) {
            try {
                _fsms.Host[fsmIndex].SetState(_fsmSnapshots[fsmIndex].CurrentState);
            } catch (Exception e) {
                Logger.Warn($"Could not enter {_fsmSnapshots[fsmIndex].CurrentState} of {Object.Host.name}: {e}");
            }
        }

        if (crawlStates.Any(c => TakeoverCrawlers.WalksOn(c.state, c.graph))) crawler!.StartCrawling();

        // (coop, 0.4) the velocity each taken-over state's entry set, lost while the original was inactive
        // (TakeoverStates.SetsVelocityAgain); a state entered again above already set it while active
        // shortcut: only the three velocity actions Act 1's takeover states use; add another if a room shows it
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count && TakeoverStates.SetsVelocityAgain(); fsmIndex++) {
            var fsm = _fsms.Host[fsmIndex];
            if (enterAgain?.Contains(fsmIndex) == true || string.IsNullOrEmpty(_fsmSnapshots[fsmIndex].CurrentState) ||
                fsm.ActiveStateName != _fsmSnapshots[fsmIndex].CurrentState) continue;
            foreach (var action in fsm.Fsm.ActiveState.Actions) {
                if (action.Enabled && action is SetVelocity2d or SetVelocityByScale or SetVelocityAsAngle) {
                    action.OnEnter();
                }
            }
        }

        // (coop, 0.7.3) a step of a state's inner script waiting on its own clip starts it again (TakeoverStates)
        foreach (var run in _fsms.Host.Where(_ => Object.Host.activeInHierarchy)
                     .SelectMany(fsm => fsm.Fsm.ActiveState?.Actions ?? []).OfType<RunFSM>()) {
            foreach (var wait in (RunFsmInner?.GetValue(run) as HutongGames.PlayMaker.Fsm)?.ActiveState?.Actions
                         .OfType<Tk2dPlayAnimationWait>().Where(a => a.Enabled && a.Active && !a.Finished) ?? []) {
                var again = TakeoverStates.ReplaysInnerClips();
                Logger.Info($"(coop) takeover of {Object.Host.name}: its inner script waits in {wait.State.Name} on {wait.ClipName.Value}, played again: {again}");
                if (!again) continue;
                wait.OnExit();
                wait.OnEnter();
            }
        }

        // (coop, 0.4) a WalkerV2 walking in the runner's state walks on (TakeoverCrawlers.StartsWalkers)
        var walker = TakeoverCrawlers.StartsWalkers() && Object.Host.activeInHierarchy
            ? Object.Host.GetComponent<WalkerV2>()
            : null;
        if (walker != null && _fsms.Host.Where((_, i) => !string.IsNullOrEmpty(_fsmSnapshots[i].CurrentState))
                .Any(fsm => TakeoverCrawlers.WalksOn(_fsmSnapshots[_fsms.Host.IndexOf(fsm)].CurrentState,
                    WalkGraph(fsm)))) {
            walker.StartWalking();
        }

        // (coop, 0.4) an old Walker walking in the runner's state walks: started first if it never was (its Start only
        // sets it up while NotReady; Unity's own call next frame then leaves it), then moving (TakeoverCrawlers.WalksIn)
        var oldWalker = TakeoverCrawlers.StartsWalkers() && Object.Host.activeInHierarchy
            ? Object.Host.GetComponent<Walker>()
            : null;
        if (oldWalker != null && _fsms.Host.Where((_, i) => !string.IsNullOrEmpty(_fsmSnapshots[i].CurrentState))
                .Any(fsm => TakeoverCrawlers.WalksIn(_fsmSnapshots[_fsms.Host.IndexOf(fsm)].CurrentState,
                    OldWalkGraph(fsm)))) {
            WalkerStart(oldWalker);
            oldWalker.StartMoving();
        }

        // shortcut: FSMs still inactive here keep RestartOnEnable off, so a later re-enable by the game won't reset
        // them; restore it on their enable if an enemy ever relies on that reset
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            var fsm = _fsms.Host[fsmIndex];
            if (fsm.gameObject.activeInHierarchy) {
                fsm.Fsm.RestartOnEnable = restartOnEnable[fsmIndex];
            }
        }

        //Logger.Debug($"  Set Active of host object to: {clientActive}, disabling client object");

        _lastIsActive = _hasParent ? Object.Host.activeSelf : Object.Host.activeInHierarchy;
        if (TakeoverStates.TellsOff(clientActive && !ownUnderOff, _lastIsActive, _hasParent, _inBattleWave)) {
            Logger.Info($"(coop) takeover of {Object.Host.name}: off under its parent here, the others told");
            SendActive(false);
        }

        // (coop, 0.7.3) an open wind clam taken over: its own air blows on, the copy's ends (ClamWind)
        if (_wind != null) {
            SettleWind(_wind, "Close");
            for (var i = 0; i < _fsms.Host.Count; i++) {
                SettleWind(_fsms.Host[i].FsmVariables.FindFsmGameObject(ClamWind.Variable)?.Value, _fsmSnapshots[i].CurrentState);
            }
        }

        foreach (var component in _components.Values) {
            component.InitializeHost(sceneHostEpoch);
        }
    }

    /// <summary>
    /// (0.7 sounds A, NOTES 2064, 2080) Each taken-over FSM whose state waits on its clip's events: the state, the
    /// clip its Tk2dPlayAnimationWithEvents plays (or "watches" for a Tk2dWatchAnimationEvents), the copy's clip, wrap,
    /// frame and whether it played, and the clip and frame MakeHost left the original playing.
    /// </summary>
    private void ClipLine(string copyClip, tk2dSpriteAnimationClip.WrapMode wrap, int copyFrame, bool copyPlaying) {
        var loopStart = _animator.Client?.GetClipByName(copyClip)?.loopStart;
        foreach (var fsm in _fsms.Host) {
            foreach (var action in fsm.Fsm.ActiveState?.Actions ?? []) {
                string? plays = action switch {
                    Tk2dPlayAnimationWithEvents play when action.Enabled &&
                        (play.animationTriggerEvent != null || play.animationCompleteEvent != null) => play.clipName.Value,
                    Tk2dWatchAnimationEvents watch when action.Enabled &&
                        (watch.animationTriggerEvent != null || watch.animationCompleteEvent != null) => "(watches)",
                    _ => null
                };
                if (plays == null) continue;
                var left = _animator.Host.CurrentClip;
                Logger.Info($"(coop) took over {Object.Host.name} in {fsm.FsmName}'s {fsm.ActiveStateName}, which " +
                            $"leaves on its clip's events: the state plays {plays}; the copy showed {copyClip} ({wrap}, " +
                            $"frame {copyFrame}, loop start {loopStart}, playing {copyPlaying}); left playing " +
                            $"{left?.name} at frame " +
                            $"{_animator.Host.CurrentFrame}");
            }
        }
    }

    /// <summary>
    /// (coop, 0.4) Whether a taken-over FSM's state waits on an event of its animator's clip (a Tk2dWatchAnimationEvents
    /// or Tk2dPlayAnimationWithEvents with an event to send; TakeoverStates.PlayOnFrame).
    /// </summary>
    private bool WaitsOnClipEvents() => _fsms.Host.Any(fsm => fsm.Fsm.ActiveState?.Actions.Any(action => action.Enabled &&
        action switch {
            Tk2dWatchAnimationEvents watch => watch.animationTriggerEvent != null || watch.animationCompleteEvent != null,
            Tk2dPlayAnimationWithEvents play => play.animationTriggerEvent != null || play.animationCompleteEvent != null,
            _ => false
        }) == true);

    /// <summary>(coop, 0.4) Whether the next host update sends every FSM's state and variables whole.</summary>
    private bool _sendsWhole;

    /// <summary>(coop, 0.4) The next host update sends every FSM's state and variables whole
    /// (EntitySpawnRules.SendsHeldSpawnWhole).</summary>
    internal void SendsFsmWhole() => _sendsWhole = true;

    /// <summary>(coop, 0.7.4) Whether the room had the original on before this entity switched it off (CrewRebuild).</summary>
    internal bool StartsOn => _originalIsActive;

    /// <summary>(coop, 0.7.4) Sends that a new enemy has this number (made), or asks the scene host for one (CrewRebuild).</summary>
    internal void SendsAnew(bool made) {
        var data = new EntityNetworkData { Type = EntityComponentType.Anew };
        data.Packet.Write(made);
        _netClient.UpdateManager.AddEntityData(Id, data);
    }

    private static readonly AccessTools.FieldRef<Crawler, bool> AllowRoofRecoil =
        AccessTools.FieldRefAccess<Crawler, bool>("allowRoofRecoil");

    /// <summary>Each state of an FSM: the isKinematic it sets on the enemy, and where it goes (TakeoverBodies).</summary>
    private static Dictionary<string, TakeoverBodies.State> KinematicGraph(PlayMakerFSM fsm) =>
        fsm.FsmStates.ToDictionary(state => state.Name, state => new TakeoverBodies.State(
            state.Actions.OfType<SetIsKinematic2d>()
                .FirstOrDefault(a => a.Enabled && a.gameObject.OwnerOption == OwnerDefaultOption.UseOwner)
                ?.isKinematic.Value,
            state.Transitions.Select(t => t.ToState).ToArray()
        ));

    /// <summary>
    /// Each state of an FSM: whether it starts a WalkerV2 for good (a StartWalkerV2 that stops it on exit does not) or
    /// stops it, and where it goes (TakeoverCrawlers.StartsWalkers).
    /// </summary>
    private static Dictionary<string, TakeoverCrawlers.State> WalkGraph(PlayMakerFSM fsm) =>
        fsm.FsmStates.ToDictionary(state => state.Name, state => new TakeoverCrawlers.State(
            state.Actions.OfType<StartWalkerV2>().Any(a => a.Enabled && !a.stopOnExit),
            state.Actions.OfType<StopWalkerV2>().Any(a => a.Enabled),
            state.Transitions.Select(t => t.ToState).ToArray()
        ));

    private static readonly System.Action<Walker> WalkerStart =
        AccessTools.MethodDelegate<System.Action<Walker>>(AccessTools.Method(typeof(Walker), "Start"));

    /// <summary>Each state of an FSM: whether it starts or stops an old Walker, and where it goes.</summary>
    private static Dictionary<string, TakeoverCrawlers.State> OldWalkGraph(PlayMakerFSM fsm) =>
        fsm.FsmStates.ToDictionary(state => state.Name, state => new TakeoverCrawlers.State(
            state.Actions.OfType<StartWalker>().Any(a => a.Enabled),
            state.Actions.OfType<StopWalker>().Any(a => a.Enabled),
            state.Transitions.Select(t => t.ToState).ToArray()
        ));

    /// <summary>Each state of an FSM: whether it starts or stops a crawler, and where it goes (TakeoverCrawlers).</summary>
    private static Dictionary<string, TakeoverCrawlers.State> CrawlGraph(PlayMakerFSM fsm) {
        var graph = new Dictionary<string, TakeoverCrawlers.State>();
        foreach (var state in fsm.FsmStates) {
            graph[state.Name] = new TakeoverCrawlers.State(
                state.Actions.Any(a => a.Enabled && a is StartCrawler),
                state.Actions.Any(a => a.Enabled && a is StopCrawler),
                state.Transitions.Select(t => t.ToState).ToArray(),
                state.Actions.OfType<SetCrawlerSpeed>().FirstOrDefault(a => a.Enabled)?.Speed.Value
            );
        }

        return graph;
    }

    /// <summary>
    /// Crawler.StartCrawling's body part, without its walk (the game's own steps, in its order), at the speed the
    /// runner's SetCrawlerSpeed left (TakeoverCrawlers.SpeedAt), else the original's own.
    /// </summary>
    private static void SetUpCrawler(Crawler crawler, float? speed) {
        crawler.Speed = speed ?? crawler.Speed; // its setter runs UpdateCrawlerType: its type, hold and recoil blocks
        var recoil = crawler.GetComponent<Recoil>();
        var floor = crawler.Type == Crawler.CrawlerTypes.Floor;
        crawler.GetComponent<Rigidbody2D>().gravityScale = floor ? 1f : 0f;
        if (floor) {
            recoil.FreezeInPlace = false;
        } else if (!AllowRoofRecoil(crawler)) {
            recoil.FreezeInPlace = true;
            recoil.SetRecoilSpeed(0f);
        } else {
            recoil.IsDownBlocked = true;
            recoil.IsUpBlocked = true;
        }
    }

    /// <summary>
    /// Updates the position of the client entity.
    /// </summary>
    /// <param name="position">The new position.</param>
    public void UpdatePosition(Math_Vector2 position) {
        if (Object.Client == null || Object.Host == null) {
            //.Warn($"Cannot update position for entity ({Id}, {Type}), client or host object is null");
            return;
        }

        // (coop, 0.7 looks) CopyDepth: an entity whose depth the host sends takes that word, not its original's depth
        var unityPos = new Vector3(
            position.X,
            position.Y,
            CopyDepth.Of(
                _components.TryGetValue(EntityComponentType.ZPosition, out var depth) ? ((ZPositionComponent) depth).Told : null,
                _hasParent,
                _hasParent ? Object.Host.transform.localPosition.z : Object.Host.transform.position.z
            )
        );

        // Child updates are relative to their parent; the predictor consumes world coordinates.
        if (_hasParent) {
            Object.Client.transform.localPosition = unityPos;
            return;
        }

        var positionInterpolation = Object.Client.GetComponent<PredictiveInterpolation>();
        if (positionInterpolation == null) {
            return;
        }

        var past = false;
        foreach (var clamp in _clamps) {
            past |= clamp != null && clamp.enabled && CopyClamps.HostPast(_hostPastClamp, position.X, position.Y,
                clamp.constrainX, clamp.xMin, clamp.xMax, clamp.constrainY, clamp.yMin, clamp.yMax);
        }

        _hostPastClamp = past;
        positionInterpolation.SetNewPosition(unityPos);
    }

    /// <summary>
    /// Updates the scale of the client entity.
    /// </summary>
    /// <param name="scale">The new scale data.</param>
    public void UpdateScale(EntityUpdate.ScaleData scale) {
        if (Object.Client == null) {
            //Logger.Warn($"Cannot update scale for entity ({Id}, {Type}), client object is null");
            return;
        }

        var transform = Object.Client.transform;
        var localScale = transform.localScale;
        var before = localScale.x;
        var logs = TurnLog.Names.Length > 0 && TurnLog.Logs(Object.Client.name);
        if (logs) TurnedElsewhere(before, "before an apply");

        if (scale.x) {
            if (scale.xFlipped) {
                var currentScaleX = localScale.x;

                if (currentScaleX > 0 != scale.xPos) {
                    currentScaleX *= -1;

                    localScale.x = currentScaleX;
                }
            } else {
                localScale.x = scale.xScale;
            }
        }

        if (scale.y) {
            if (scale.yFlipped) {
                var currentScaleY = localScale.y;

                if (currentScaleY > 0 != scale.yPos) {
                    currentScaleY *= -1;

                    localScale.y = currentScaleY;
                }
            } else {
                localScale.y = scale.yScale;
            }
        }

        if (scale.z) {
            if (scale.zFlipped) {
                var currentScaleZ = localScale.z;

                if (currentScaleZ > 0 != scale.zPos) {
                    currentScaleZ *= -1;

                    localScale.z = currentScaleZ;
                }
            } else {
                localScale.z = scale.zScale;
            }
        }

        transform.localScale = localScale;
        if (!logs) return;
        TurnLog.Add(TurnLogNow(), FormattableString.Invariant(
            $"{Object.Client.name} got x {scale.x} flipped {scale.xFlipped} pos {scale.xPos} xScale {scale.xScale}: {before} to {localScale.x}, frame {Time.frameCount}"
        ));
        _turnSeenX = localScale.x;
    }

    /// <summary>(coop, 0.7.1, print only) A facing set since TurnLog last saw it, by anything but our apply (the copy's
    /// own FSMs), told with each of the copy's FSM states.</summary>
    private void TurnedElsewhere(float now, string when) {
        if (!float.IsNaN(_turnSeenX) && now != _turnSeenX) {
            var states = string.Join(", ", Object.Client.GetComponents<PlayMakerFSM>()
                .Select(fsm => fsm.FsmName + ":" + fsm.ActiveStateName));
            TurnLog.Add(TurnLogNow(), FormattableString.Invariant(
                $"{Object.Client.name} set elsewhere {when}: {_turnSeenX} to {now}, frame {Time.frameCount}; {states}"
            ));
        }

        _turnSeenX = now;
    }

    private static double TurnLogNow() => TurnLog.Now();

    /// <summary>
    /// (coop, 0.7) A body's clip from its unreliable update, numbered by the scene host's game and sent in several
    /// sends in a row (AnimationRepeats): only a newer one plays, so a repeat never restarts it (EntityParenting.PlaysClip).
    /// </summary>
    public void UpdateAnimation(
        byte animationId,
        tk2dSpriteAnimationClip.WrapMode wrapMode,
        bool alreadyInSceneUpdate,
        uint epoch,
        ushort order
    ) {
        var newer = EntityParenting.PlaysClip(epoch, order, _childAnimationEpoch, _lastChildAnimationOrder, false);
        if (Object.Client != null && TurnLog.Names.Length > 0 && TurnLog.Logs(Object.Client.name)) {
            TurnLog.Add(TurnLog.Now(), FormattableString.Invariant(
                $"{Object.Client.name} clip got {animationId} #{order} (newer {newer}), frame {Time.frameCount}"
            ));
        }
        if (!EntityParenting.PlaysClip(epoch, order, _childAnimationEpoch, _lastChildAnimationOrder,
                alreadyInSceneUpdate)) return;
        if (newer) {
            _childAnimationEpoch = epoch;
            _lastChildAnimationOrder = order;
        }

        UpdateAnimation(animationId, wrapMode, alreadyInSceneUpdate);
    }

    /// <summary>
    /// Updates the animation of the client entity.
    /// </summary>
    /// <param name="animationId">The ID of the animation.</param>
    /// <param name="wrapMode">The wrap mode of the animation clip.</param>
    /// <param name="alreadyInSceneUpdate">Whether this update is when entering a new scene.</param>
    public void UpdateAnimation(
        byte animationId,
        tk2dSpriteAnimationClip.WrapMode wrapMode,
        bool alreadyInSceneUpdate
    ) {
        if (_animator.Client == null || CopyRunsOwnCatch()) {
            //Logger.Warn($"Entity '{Object.Client.name}' received animation while client animator does not exist");
            return;
        }

        if (!_animationClipNameIds.TryGetValue(animationId, out var clipName)) {
            //Logger.Warn($"Entity '{Object.Client.name}' received unknown animation ID: {animationId}");
            return;
        }

        //Logger.Info($"Entity '{Object.Client.name}' received animation: {animationId}, {clipName}, {wrapMode}");

        // All paths lead to calling the Play method of the sprite animator that is hooked, so we allow the call
        // through the hook
        _allowClientAnimation = true;
        var clipBefore = _animator.Client.CurrentClip?.name;

        if (alreadyInSceneUpdate) {
            // Since this is an animation update from an entity that was already present in a scene,
            // we need to determine where to start playing this specific animation
            LateUpdateAnimation(_animator.Client, clipName, wrapMode);
        }

        // (coop, 0.7.1 hits) a landing whose box opens with its clip: at its place first (the update's place came before)
        if (CopyLandings.PlacesAt(Type, clipName, Object.Client.scene.name) && CopyLandings.PlacesLandings() && !_hasParent &&
            Object.Client.GetComponent<PredictiveInterpolation>() is { LastSent: { } landed } interpolation) {
            interpolation.SetNewState(landed, isTeleport: true);
            // a clamped copy (Library_09's) went back to its last placed spot for the next physics step, and hit up there
            interpolation.PlaceAt(landed);
        }

        // Otherwise, default to just playing the clip
        _animator.Client.Play(clipName);

        // a late entry's catch-up holds a clip long begun
        if (_isControlled && !alreadyInSceneUpdate && DigSounds.Plays(Type, clipName, clipBefore)) PlayDig(clipName);
    }

    /// <summary>(coop, 0.7.1) The sound that the copy's own inner script plays with this clip (DigSounds).</summary>
    private void PlayDig(string clipName) {
        foreach (var run in _fsms.Client.SelectMany(f => f.FsmStates).SelectMany(s => s.Actions).OfType<RunFSM>()) {
            var state = (RunFsmInner?.GetValue(run) as HutongGames.PlayMaker.Fsm)?.States.FirstOrDefault(s => s.Actions.Any(a =>
                a is Tk2dPlayAnimation play && play.clipName.Value == clipName ||
                a is Tk2dPlayAnimationWithEvents wait && wait.clipName.Value == clipName));
            var sounds = state?.Actions.OfType<PlayAudioEvent>().Where(a => a.Enabled).ToArray();
            if (sounds is not { Length: > 0 }) continue;
            foreach (var sound in sounds) sound.OnEnter();
            return;
        }
    }

    private static readonly FieldInfo? RunFsmInner =
        typeof(RunFSMAction).GetField("runFsm", BindingFlags.Instance | BindingFlags.NonPublic);

    private WalkerV2? _hostWalker;
    private UnityEngine.Events.UnityAction<bool>? _onWalking, _onRunning;

    /// <summary>(coop) The scene host's walker events go to every copy (WalkEvents).</summary>
    private void ListenToWalker() {
        _hostWalker = Object.Host != null ? Object.Host.GetComponent<WalkerV2>() : null;
        if (_hostWalker == null) return;
        _onWalking = on => SendWalkEvent(false, on);
        _onRunning = on => SendWalkEvent(true, on);
        _hostWalker.OnWalking?.AddListener(_onWalking);
        _hostWalker.OnRunning?.AddListener(_onRunning);
    }

    private void SendWalkEvent(bool running, bool on) {
        if (_isControlled || !CopiesWalkEvents()) return;
        var data = new EntityNetworkData { Type = EntityComponentType.WalkEvent };
        data.Packet.Write(WalkEvents.Encode(running, on));
        _netClient.UpdateManager.AddEntityData(Id, data);
    }

    /// <summary>(coop, 0.7 hits) A prop the scene host's enemy or its throw hit (PropHits): from that game only.</summary>
    private void SendPropHit(EntityNetworkData data) {
        if (_isControlled) return;
        _netClient.UpdateManager.AddEntityData(Id, data);
    }

    /// <summary>(coop) The bone segments this copy presses because the scene host's game sent them (CopyPresses).</summary>
    private readonly HashSet<BoneSegment> _bonesPressed = [];

    /// <summary>(coop, 0.7.1 world) The places of the segments the scene host's enemy holds down (CopyPressRule.Hold).</summary>
    private readonly List<(float X, float Y)> _bonesHeld = [];

    /// <summary>(coop) The scene host's enemy began or stopped touching a bone segment: sent by its place, with the
    /// places of every segment it now holds down, for a late entry's catch-up.</summary>
    private void SendBonePress(Vector2 at, bool press) {
        if (_isControlled || !CopyPresses.HoldsCopyPresses()) return;
        CopyPressRule.Hold(_bonesHeld, at.x, at.y, press);
        var data = new EntityNetworkData { Type = EntityComponentType.BonePress };
        data.Packet.Write(at.x);
        data.Packet.Write(at.y);
        data.Packet.Write(press);
        var count = System.Math.Min(_bonesHeld.Count, byte.MaxValue);
        data.Packet.Write((byte) count);
        for (var i = 0; i < count; i++) {
            data.Packet.Write(_bonesHeld[i].X);
            data.Packet.Write(_bonesHeld[i].Y);
        }

        _netClient.UpdateManager.AddEntityData(Id, data);
    }

    /// <summary>
    /// (coop) The copy presses or lets go the sent segment with its box. A late entry's catch-up holds down, quietly,
    /// every segment the enemy holds (0.7.1 world): its presses' dusts are long past, but the segments stood up on that
    /// player's screen until the enemy next stepped (Bone_03, NOTES 2691).
    /// </summary>
    private void PressSentBone(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!_isControlled || data.Packet.Length < 10 || Object.Client == null || !CopyPresses.HoldsCopyPresses()) return;
        var x = data.Packet.ReadFloat();
        var y = data.Packet.ReadFloat();
        var press = data.Packet.ReadBool();
        int held = data.Packet.ReadByte();
        var box = Object.Client.GetComponent<Collider2D>();
        if (box == null || data.Packet.Length != 10 + 8 * held) return;
        if (alreadyInSceneUpdate) {
            if (!CopyPresses.CatchesUpPresses()) return;
            for (var i = 0; i < held; i++) {
                var at = CopyPresses.At(data.Packet.ReadFloat(), data.Packet.ReadFloat());
                if (at != null && _bonesPressed.Add(at)) CopyPresses.PressQuietly(at, box);
            }

            return;
        }

        var segment = CopyPresses.At(x, y);
        if (segment == null) return;
        if (press ? _bonesPressed.Add(segment) : _bonesPressed.Remove(segment)) CopyPresses.Press(segment, box, press);
    }

    /// <summary>(coop) The copy lets go every segment it pressed (a take-over, or the entity gone).</summary>
    private void LetGoBones() {
        var box = Object.Client != null ? Object.Client.GetComponent<Collider2D>() : null;
        foreach (var segment in _bonesPressed) {
            if (box != null) CopyPresses.Press(segment, box, false);
        }

        _bonesPressed.Clear();
    }

    /// <summary>(coop) Whether a copy's walker fires the scene host's walker events. Not inlined: walk_events' twin
    /// skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CopiesWalkEvents() => true;

    /// <summary>(coop, 0.3.21) The copy's loop sources not playing before a walk event.</summary>
    private static List<AudioSource> SilentLoops(GameObject copy) {
        var silent = new List<AudioSource>();
        foreach (var source in copy.GetComponentsInChildren<AudioSource>(true)) {
            if (source.loop && !source.isPlaying) silent.Add(source);
        }

        return silent;
    }

    /// <summary>
    /// (coop, 0.3.21) A copy's loop the walk event's switch started counts as just played: it plays on awake, with no
    /// Play for GamePatcher's hook to see, so it still stood at its first sample when the scene host's loop report came
    /// and the loop follow played it again from its start (Bone_09's Dock Worker (2) copy's Walk Voice Loop, "extra:
    /// Dock_Worker_idle_loop 1" in both orders, 2026-11-11_095325-enemies-pair4 and _100050-enemies-pair4).
    /// </summary>
    private static void MarkAwakeLoops(List<AudioSource> silent) {
        if (!MarksAwakeLoops()) return;
        foreach (var source in silent) {
            if (source != null && source.isPlaying) LoopStarts.Played(source, Time.unscaledTime);
        }
    }

    /// <summary>Not inlined: the walk_loop_starts check's twin skips it (the loop follow plays the copy's walk loop
    /// again).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool MarksAwakeLoops() => true;

    /// <summary>(coop) WalkerV2's private alert, which its walk plays as a hero comes near (StartleSound).</summary>
    private static readonly FieldInfo? WalkerAggroSound =
        typeof(WalkerV2).GetField("aggroSound", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>(coop) Whether a copy plays its walker's alert with the host's startle (the scene host's game sends it,
    /// the others play it). Not inlined: walker_alert's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool PlaysStartleSound() => true;

    /// <summary>(coop) Whether entities share one hook on each game-wide method (Animated). Not inlined: shared_hooks'
    /// twin skips it, and each entity made after then hooks the three methods itself, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SharesHooks() => true;

    private static readonly MethodInfo PlayMethod = typeof(tk2dSpriteAnimator).GetMethod(
        nameof(tk2dSpriteAnimator.Play), [typeof(tk2dSpriteAnimationClip), typeof(float), typeof(float)])!;

    private static readonly MethodInfo RecycleMethod = typeof(ObjectPool).GetMethod(nameof(ObjectPool.Recycle),
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static, null,
        [typeof(GameObject)], null)!;

    private static readonly MethodInfo ActivateMethod = typeof(ActivateGameObject).GetMethod(
        nameof(ActivateGameObject.OnEnter), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!;

    /// <summary>(coop) Keys by reference: Unity's Equals calls any two destroyed objects equal, and asks the engine.</summary>
    private sealed class ByReference<T> : IEqualityComparer<T> where T : class {
        public static readonly ByReference<T> Instance = new();
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }

    /// <summary>(coop) The three shared hooks, once (SharesHooks).</summary>
    private static void MakeSharedHooks() {
        _sharedPlayHook ??= new Hook(PlayMethod, SharedAnimationPlayed);
        _sharedRecycleHook ??= new Hook(RecycleMethod, SharedRecycle);
        _sharedActivateHook ??= new Hook(ActivateMethod, SharedActivate);
    }

    /// <summary>(coop) Takes this entity's key out of a shared hook's map, unless another entity has it now.</summary>
    private void Forget<TKey>(Dictionary<TKey, Entity> map, TKey? key) where TKey : class {
        if (key is not null && map.TryGetValue(key, out var entity) && ReferenceEquals(entity, this)) map.Remove(key);
    }

    private static void SharedAnimationPlayed(Action<tk2dSpriteAnimator, tk2dSpriteAnimationClip, float, float> orig,
        tk2dSpriteAnimator self, tk2dSpriteAnimationClip clip, float clipStartTime, float overrideFps) {
        if (Animated.Count > 0 && self is not null && Animated.TryGetValue(self, out var entity)) {
            entity.OnAnimationPlayed(orig, self, clip, clipStartTime, overrideFps);
        } else {
            orig(self!, clip, clipStartTime, overrideFps);
        }
    }

    /// <summary>(coop, 0.7.3) Whether this enemy comes back at this player's bench rest (BenchRespawns).</summary>
    internal static bool AnswersBench(GameObject obj) {
        if (CopyObjects.ContainsKey(obj)) return BenchRespawns.Answers(true, false, true);
        var of = CopyObjects.Values.FirstOrDefault(e => e.Object.Host == obj);
        return BenchRespawns.Answers(false, of != null, of is { _isControlled: true });
    }

    private static void SharedRecycle(Action<GameObject> orig, GameObject obj) {
        if (CopyObjects.Count > 0 && obj is not null && CopyObjects.TryGetValue(obj, out var entity)) {
            entity.ObjectPoolOnRecycleGameObject(orig, obj);
        } else {
            orig(obj!);
        }
    }

    private static void SharedActivate(Action<ActivateGameObject> orig, ActivateGameObject self) {
        if (HeldHosts.Count > 0 && self.Fsm?.GetOwnerDefaultTarget(self.gameObject) is { } target &&
            HeldHosts.TryGetValue(target, out var entity)) {
            entity.OnDoActivateGameObject(orig, self);
        } else {
            orig(self);
        }
    }

    /// <summary>(coop) The copy's walker plays its own alert where it stands (StartleSound).</summary>
    private void PlayStartle() {
        var walker = _animator.Client != null ? _animator.Client.GetComponent<WalkerV2>() : null;
        if (walker != null && WalkerAggroSound?.GetValue(walker) is AudioEventRandom alert) {
            alert.SpawnAndPlayOneShot(walker.transform.position);
        }
    }

    /// <summary>
    /// Update the animation for the given animator with the given clip name and wrap mode. This assumes that we need
    /// to replicate animation behaviour for a late update.
    /// </summary>
    /// <param name="animator">The sprite animator to update.</param>
    /// <param name="clipName">The name of the animation clip.</param>
    /// <param name="wrapMode">The wrap mode for the animation.</param>
    private void LateUpdateAnimation(
        tk2dSpriteAnimator animator,
        string? clipName,
        tk2dSpriteAnimationClip.WrapMode wrapMode
    ) {
        if (wrapMode == tk2dSpriteAnimationClip.WrapMode.Loop) {
            animator.Play(clipName);
            return;
        }

        var clip = animator.GetClipByName(clipName);

        //Logger.Debug($"Entity ({Id}, {Type}) LateUpdateAnimation: {clip.name}, {wrapMode}");

        switch (wrapMode) {
            case tk2dSpriteAnimationClip.WrapMode.LoopSection:
                // The clip loops in a specific section in the frames, so we start playing
                // it from the start of that section
                animator.PlayFromFrame(clipName, clip.loopStart);
                return;
            case tk2dSpriteAnimationClip.WrapMode.Once or tk2dSpriteAnimationClip.WrapMode.Single: {
                // Since the clip was played once, it stops on the last frame,
                // so we emulate that by only "playing" the last frame of the clip
                var clipLength = clip.frames.Length;
                animator.PlayFromFrame(clipName, clipLength - 1);

                // Logger.Info(
                // $"  Played animation: {clipName}, {clipLength - 1} on {_animator.Client.name}, {_animator.Client.GetHashCode()}");
                break;
            }
        }
    }

    /// <summary>Whether this copy has sent its start-up presence events in this game.</summary>
    private bool _announced;

    /// <summary>
    /// Sends, once, the presence register events the original sends at its start (CopyPresence): the copy's FSMs are
    /// off, so this game's listeners (Sherma at the bone gate) never heard them.
    /// </summary>
    private void Announce() {
        _announced = true;
        foreach (var fsm in _fsms.Client) {
            foreach (var state in fsm.FsmStates) {
                foreach (var action in state.Actions) {
                    if (action is SendEventToRegister send && CopyPresence.Announces(send.eventName?.Value)) {
                        EventRegister.SendEvent(send.eventName!.Value);
                    }
                }
            }
        }
    }

    /// <summary>(coop, 0.7 looks) Sends the active state with its next number (TurnOrder).</summary>
    private void SendActive(bool active) {
        var stamp = _activeStamp.Next();
        _activeSent = stamp;
        _netClient.UpdateManager.UpdateEntityIsActive(Id, active, stamp);
    }

    /// <summary>(coop, 0.7 looks) Whether a received active state is applied: not a resent one older than the last
    /// applied (TurnOrder; its twin, TurnOrder.DropsOld skipped, applies it), which leaves a print line.</summary>
    public bool TakesActive(bool active, uint epoch, ushort number) {
        if (_activeStamp.Takes(epoch, number)) {
            ActiveUnknown = false;
            return true;
        }

        Logger.Info($"Entity {Id} ('{(Object.Client != null ? Object.Client.name : "gone")}'): (coop) a resent " +
                    $"older active {active} dropped ({epoch}/{number})");
        return false;
    }

    /// <summary>
    /// Updates whether the game object for the client entity is active.
    /// </summary>
    /// <param name="active">The new value for active.</param>
    public void UpdateIsActive(bool active) {
        if (Object.Client != null) {
            //Logger.Info($"Entity '{Object.Client.name}' received active: {active}");
            if (!active && _followedDeath != null && _isControlled) {
                // (coop, 0.4 enemies Task 6) its hide waits for its death (HideWaits)
                NoteDeath();
                var now = Time.unscaledTime;
                if (HideWaits.Due(CopyAlive(), CopyHurt(), _seenDeadAt, now, RoundTripS()) > now) {
                    _hideCameAt ??= now;
                    Logger.Debug($"(coop) hide of {Object.Client.name} waits for its death: alive {CopyAlive()}, " +
                                 $"seen dead {(_seenDeadAt is { } d ? $"{now - d:0.000} s ago" : "no")}");
                    return;
                }
            }

            _hideCameAt = null;
            ApplyHeldRenderer();
            if (active) _seenDeadAt = null;
            // (coop, 0.7 hits) print only, NOTES 2040
            if (active && !Object.Client.activeSelf) Component.TurnOnPrint.Line("Active take", Object.Client);
            if (active) RevivesAtRest(Object.Client);
            if (!active) EntityFsmActions.EndCopyActions(Object.Client, takenOver: false);
            Component.SelfOffWatch.BySsmp(() => Object.Client.SetActive(active));
            if (active) SetsUpItems(Object.Client);
            if (active && _isControlled && !_announced) Announce();
        } else {
            //Logger.Warn($"Entity ({Id}, {Type}) could not update active, because client object is null");
        }
    }

    /// <summary>
    /// (coop, 0.7.3) An enemy a bench rest brought back in the scene host's game: its copy had died by the game's own Die, and
    /// HealthManager switches one marked dead off again as it comes on. As RespawnEnemyInScene does to the original: alive,
    /// and its body gone. Its health and place come with the scene host's.
    /// </summary>
    private static void RevivesAtRest(GameObject copy) {
        if (copy.activeSelf || !copy.TryGetComponent<RespawnEnemyInScene>(out var respawn) || respawn.healthManager == null ||
            !respawn.healthManager.isDead || !BenchRespawns.CopiesRevive()) return;
        respawn.healthManager.SetIsDead(false);
        if (respawn.emittedCorpse != null) {
            if (respawn.deathEffects.IsCorpseRecyclable) respawn.emittedCorpse.Recycle();
            else respawn.emittedCorpse.SetActive(false);
        }

        respawn.emittedCorpse = null;
        respawn.corpseVisibility = null;
        Logger.Info($"(coop) bench rest: {copy.name} is back, as in the scene host's game");
    }

    /// <summary>(coop, 0.4 enemies Task 6) Notes when the copy that follows its scripted death is first seen dead here,
    /// and applies the scene host's hide that waited for its death once it is due.</summary>
    private void FollowsDeathThenHide() {
        NoteDeath();
        if (_hideCameAt == null && _rendererCameAt is { } rendererCame && (!_isControlled || Time.unscaledTime >=
                HideWaits.Due(CopyAlive(), CopyHurt(), _seenDeadAt, rendererCame, RoundTripS())))
            ApplyHeldRenderer();
        if (_hideCameAt is not { } came) return;
        if (!_isControlled || Object.Client == null) {
            _hideCameAt = null;
            ApplyHeldRenderer();
            return;
        }

        if (Time.unscaledTime < HideWaits.Due(CopyAlive(), CopyHurt(), _seenDeadAt, came, RoundTripS())) return;
        _hideCameAt = null;
        ApplyHeldRenderer();
        Logger.Debug($"(coop) hide of {Object.Client.name} applied {Time.unscaledTime - came:0.000} s after it came, " +
                     $"alive {CopyAlive()}");
        EntityFsmActions.EndCopyActions(Object.Client, takenOver: false);
        Object.Client.SetActive(false);
    }

    private void ApplyHeldRenderer() {
        _rendererCameAt = null;
        if (_heldRendererOn is not { } on) return;
        _heldRendererOn = null;
        if (_components.TryGetValue(EntityComponentType.MeshRenderer, out var c) && c is MeshRendererComponent mesh)
            mesh.SetEnabled(on);
        else if (Object.Client != null && Object.Client.TryGetComponent<MeshRenderer>(out var own))
            own.enabled = on;
    }

    /// <summary>(coop) Whether this renderer change of a copy that follows its death waits (and is kept to apply later):
    /// any while its hide waits; a switch-off while its death has yet to show, as HideWaits times a hide from now. A
    /// change that does not wait drops one held before it (a later switch-on wins).</summary>
    private bool HoldsRenderer(bool on, string how) {
        NoteDeath();
        var now = Time.unscaledTime;
        if (_hideCameAt == null && (on || !_isControlled ||
                                    HideWaits.Due(CopyAlive(), CopyHurt(), _seenDeadAt, now, RoundTripS()) <= now)) {
            _heldRendererOn = null;
            _rendererCameAt = null;
            return false;
        }

        _heldRendererOn = on;
        if (_hideCameAt == null) _rendererCameAt ??= now;
        Logger.Debug($"(coop) renderer of {Object.Client?.name} held with its {(_hideCameAt != null ? "hide" : "death")} " +
                     $"({how})");
        return true;
    }

    private void NoteDeath() {
        // its scripted death puts its health at 0 at once and marks it dead only later, in its animation (wasp_drop
        // --lag 50 friend first: hidden at 0 health in the frame its death came)
        if (_seenDeadAt == null && _followedDeath != null && (_followedDeath.isDead || _followedDeath.hp <= 0))
            _seenDeadAt = Time.unscaledTime;
    }

    private bool CopyAlive() => _followedDeath != null && !_followedDeath.isDead && _followedDeath.hp > 0;

    private bool CopyHurt() => _followedDeath != null && _followedDeath.hp < _followedStartHp;

    private float RoundTripS() => _netClient.UpdateManager.AverageRtt / 1000f;

    /// <summary>
    /// Updates generic data for the client entity.
    /// </summary>
    /// <param name="entityNetworkData">A list of data to update the client entity with.</param>
    /// <param name="alreadyInSceneUpdate">Whether this data is from an already in scene update.</param>
    /// <param name="late">(coop) Whether the data waited seconds for this entity: its followed throws are left out
    /// (LateSpawns).</param>
    /// <returns>(coop) The index the data stopped at for the next frame, with a death still to come
    /// (DeathOrder.WaitsForBox); -1 when all was applied.</returns>
    public int UpdateData(List<EntityNetworkData> entityNetworkData, bool alreadyInSceneUpdate, bool late = false) {
        var death = entityNetworkData.FindIndex(d => d.Type == EntityComponentType.Death);
        var lastBox = death < 0
            ? -1
            : entityNetworkData.FindLastIndex(death, d => d.Type == EntityComponentType.DamageHero);
        for (var i = 0; i < entityNetworkData.Count; i++) {
            var data = entityNetworkData[i];
            if (death >= 0 && _isControlled &&
                DeathOrder.WaitsForBox(i, lastBox, death, BoxOnFrame(), Time.frameCount)) {
                return i;
            }

            try {
                UpdateItem(data, alreadyInSceneUpdate, late);
            } catch (Exception e) {
                // (coop, 0.7 hits) one item that fails (a replayed hit with no source threw in the game's own Hit) loses
                // only itself: the rest of the update still applies
                Logger.Error($"(coop) {Type} entity {Id}: its {data.Type} data failed, the rest of the update goes on: {e}");
            }
        }

        return -1;
    }

    /// <summary>(coop, 0.7.1 hits) Whether this copy catches this game's own hero (TakeoverStates.RunsOwnCatch).</summary>
    private bool CopyRunsOwnCatch() {
        if (!_isControlled || _fsms.Client == null) return false;
        foreach (var f in _fsms.Client) {  // asked for each clip a copy is refused: a copy's FSMs are off, so no garbage
            if (f != null && f.enabled && RunsOwnCatch(f)) return true;
        }

        return false;
    }

    private static bool RunsOwnCatch(PlayMakerFSM fsm) =>
        TakeoverStates.RunsOwnCatch(fsm.ActiveStateName, name => fsm.GetStateOrNull(name) != null);

    /// <summary>(coop, 0.7.3) The original's hurt boxes, in the order a HeroHit names them; empty for other kinds.</summary>
    private DamageHero[] _hurtBoxes = [];

    /// <summary>(coop, 0.7.3) Tells the scene host when a box of this copy hurts this game's player (HeroHits).</summary>
    private void SharesHeroHits(DamageHero[] originals, DamageHero[] boxes) {
        _hurtBoxes = originals;
        for (var i = 0; i < boxes.Length; i++) {
            if (boxes[i] == null) continue;
            var box = (byte) i;
            boxes[i].HeroDamaged += () => {
                if (!_isControlled) return;
                Logger.Info($"(coop) {Object.Client.name} hurt this game's player, box {box}: sent to the scene host");
                var data = new EntityNetworkData { Type = EntityComponentType.HeroHit };
                data.Packet.Write(box);
                _netClient.UpdateManager.AddEntityData(Id, data);
            };
        }
    }

    /// <summary>One item of an entity update applied (UpdateData).</summary>
    private void UpdateItem(EntityNetworkData data, bool alreadyInSceneUpdate, bool late) {
        if (data.Type == EntityComponentType.ThrownBreak) {
            // (coop, 0.6) another game's copy of a throw broke on that game's player (see ThrownBreaks)
            Thrown?.Update(data, alreadyInSceneUpdate);
            return;
        }

        if (data.Type == EntityComponentType.HeroHit) {
            // (coop, 0.7.3) another game's copy hurt that game's player; a late entry's catch-up holds an old one
            if (_isControlled || alreadyInSceneUpdate || data.Packet.Length != 1 || Object.Host == null) return;
            var box = data.Packet.ReadByte();
            Logger.Info($"(coop) {Object.Host.name} hurt another game's player, box {box} of {_hurtBoxes.Length}, in " +
                        $"{ControlState(Object.Host)}");
            if (box < _hurtBoxes.Length && _hurtBoxes[box] != null) _hurtBoxes[box].SendHeroDamagedEvent();
            return;
        }

        if (data.Type == EntityComponentType.WalkEvent) {
            // shortcut: a late player's catch-up holds only the last event (walking or running); send both if a
            // copy is ever found in the wrong one
            if (!_isControlled || data.Packet.Length != 1 || !CopiesWalkEvents()) return;
            var walker = Object.Client != null ? Object.Client.GetComponent<WalkerV2>() : null;
            if (walker == null) return;
            var (running, on) = WalkEvents.Decode(data.Packet.ReadByte());
            var silent = SilentLoops(Object.Client);
            (running ? walker.OnRunning : walker.OnWalking)?.Invoke(on);
            MarkAwakeLoops(silent);
            return;
        }

        if (data.Type == EntityComponentType.BonePress) {
            PressSentBone(data, alreadyInSceneUpdate);
            return;
        }

        if (data.Type == EntityComponentType.PropHit) {
            // a late entry's catch-up passes it by: the room it loads has its own props
            if (alreadyInSceneUpdate || !PropShare.Shares()) return;
            if (_isControlled) PropHits.Apply(data, Object.Client, (n, i) => Thrown?.CopyDamager(n, i), (n, i, s) => Thrown?.TakesPustule(n, i, s));
            else PropHits.ApplyToOriginal(data, n => Thrown?.Original(n), (n, e, s, h) => Thrown?.TakesSpikes(n, e, s, h),
                (n, i, s) => Thrown?.TakesPustule(n, i, s));
            return;
        }

        if (data.Type == EntityComponentType.Startle) {
            // a late entry's catch-up holds the last one, long played
            if (_isControlled && !alreadyInSceneUpdate && PlaysStartleSound()) PlayStartle();
            return;
        }

        if (data.Type == EntityComponentType.ChildAnimation) {
            if (!_isControlled || !_hasParent || data.Packet.Length != 8) return;
            var epoch = data.Packet.ReadUInt();
            var order = data.Packet.ReadUShort();
            if (EntityParenting.IsOldChildAnimation(epoch, order, _childAnimationEpoch, _lastChildAnimationOrder))
                return;
            _childAnimationEpoch = epoch;
            _lastChildAnimationOrder = order;
            var animationId = data.Packet.ReadByte();
            var wrapMode = (tk2dSpriteAnimationClip.WrapMode) data.Packet.ReadByte();
            UpdateAnimation(animationId, wrapMode, alreadyInSceneUpdate);
            return;
        }

        if (data.Type == EntityComponentType.Fsm) {
            PlayMakerFSM fsm;

            if (_fsms.Client == null || CopyRunsOwnCatch()) {
                return;
            }

            if (_fsms.Client.Count > 1) {
                // Do a check on the length of the data
                if (data.Packet.Length < 3) {
                    return;
                }

                var fsmIndex = data.Packet.ReadByte();
                if (fsmIndex >= _fsms.Client.Count) {
                    return;
                }

                fsm = _fsms.Client[fsmIndex];
            } else {
                // Do a check on the length of the data
                if (data.Packet.Length < 2) {
                    return;
                }

                if (_fsms.Client.Count == 0) {
                    return;
                }

                fsm = _fsms.Client[0];
            }

            if (fsm == null || fsm.FsmStates == null) {
                return;
            }

            KeepFound(fsm);
            var stateIndex = data.Packet.ReadByte();
            var actionIndex = data.Packet.ReadByte();

            // (coop, 0.7.3) a sound of the copy's own inner script (InnerSounds)
            if (stateIndex == InnerSounds.State) {
                var sounds = InnerSoundsOf(fsm);
                if (actionIndex < sounds.Count) EntityFsmActions.ApplyNetworkDataFromAction(data, sounds[actionIndex]);
                return;
            }

            if (stateIndex >= fsm.FsmStates.Length) {
                return;
            }

            var state = fsm.FsmStates[stateIndex];
            if (state?.Actions == null || actionIndex >= state.Actions.Length) {
                return;
            }

            var action = state.Actions[actionIndex];

            //Logger.Info(
            //    $"Received entity network data for FSM: {fsm.Fsm.Name}, {state.Name}, {actionIndex} ({action.GetType()})"
            //);

            // (coop) a throw it spawned seconds ago has ended or moved on in the scene host's game; one still out
            // comes back at its place from the next thrown update. Anything else still plays (LateSpawns). The scene
            // host's number comes after the spawn's place and rotation (6 floats)
            // (coop, 0.6 enemies B) and so does one whose throw this game already copied from that update, which
            // came first (ThrownCopies.SkipsReplay: else both showed)
            if (action is SpawnObjectFromGlobalPool leftOut &&
                (LateSpawns.Skips(late, data.Packet.PeekByte(6 * sizeof(float)), Thrown != null) ||
                 ThrownCopies.SkipsReplay(Thrown?.CopiedFirst(data.Packet.PeekByte(6 * sizeof(float))) == true))) {
                // (coop, 0.7.1 hits) the state's next steps are for this throw, not the one spawned before it
                if (leftOut.storeObject != null) {
                    leftOut.storeObject.Value = ThrownCopies.StoredAfterSkip(leftOut.storeObject.Value);
                }

                return;
            }

            // (coop) the copy's own renderer turned by its FSM waits with a hide that waits for its death, or a
            // switch-off for that death (HoldsRenderer)
            if (_followedDeath != null && action is SetMeshRenderer setMesh &&
                setMesh.Fsm.GetOwnerDefaultTarget(setMesh.gameObject) == Object.Client &&
                HoldsRenderer(setMesh.active.Value, "action")) return;

            // (coop, 0.7 hits) a copy box the damage words switch: its replayed delayed switch is left out
            // (DamagePairs.SkipsDelayedSwitch; Lace's Combo Slash went off one frame after the words' on)
            if (action is ActivateGameObjectDelay delayedSwitch &&
                _components.TryGetValue(EntityComponentType.DamageHero, out var delayedBoxes) &&
                delayedBoxes is DamageHeroComponent switchedBoxes &&
                DamagePairs.SkipsDelayedSwitch(
                    switchedBoxes.SwitchesCopyBox(delayedSwitch.Fsm.GetOwnerDefaultTarget(delayedSwitch.gameObject))))
                return;

            EntityFsmActions.ApplyNetworkDataFromAction(data, action);
            KeepCopyStill();

            // The scene host's number for what it spawned (see ThrownComponent)
            if (action is SpawnObjectFromGlobalPool spawn) {
                var number = data.Packet.ReadByte();
                if (spawn.gameObject?.Value != null) {
                    Thrown?.Follow(number, spawn.storeObject.Value);
                }
            }

            return;
        }

        // (coop) a renderer update of a copy that follows its death waits with its hide, or a switch-off for its
        // death (HoldsRenderer)
        // shortcut: the mesh renderer only (the Wasp's); hold the sprite renderer too if a sprite copy goes undrawn
        if (_followedDeath != null && data.Type == EntityComponentType.MeshRenderer) {
            var on = data.Packet.ReadBool();
            if (!HoldsRenderer(on, "update") &&
                _components.TryGetValue(EntityComponentType.MeshRenderer, out var meshComponent) &&
                meshComponent is MeshRendererComponent mesh) mesh.SetEnabled(on);
            return;
        }

        if (_components.TryGetValue(data.Type, out var component)) {
            component.Update(data, alreadyInSceneUpdate);
        } else if (data.Type == EntityComponentType.Music) {
            // The room's one music component can sit on another enemy here than in the scene host's game
            MusicComponent.Instance?.Update(data, alreadyInSceneUpdate);
        }
    }

    /// <summary>(coop) The frame the scene host's data last turned a hurt box of the copy on, or -1.</summary>
    private int BoxOnFrame() =>
        _components.TryGetValue(EntityComponentType.DamageHero, out var component) &&
        component is DamageHeroComponent damage ? damage.BoxOnFrame : -1;

    /// <summary>
    /// Update the FSMs of the host entity to prepare for host transfer or disconnects.
    /// </summary>
    /// <summary>
    /// (coop) After a replayed action: the copy's own body keeps no velocity when it is kinematic and placed each frame
    /// by PredictiveInterpolation (<see cref="ReplayedVelocity"/>).
    /// </summary>
    private void KeepCopyStill() {
        if (Object.Client == null || !Object.Client.TryGetComponent<Rigidbody2D>(out var body)) return;
        if (ReplayedVelocity.Drops(body.isKinematic, Object.Client.TryGetComponent<PredictiveInterpolation>(out _))) {
            body.velocity = Vector2.zero;
        }
    }

    /// <summary>(coop, 0.7.3) A wind clam's air told what the clam's state asks of it (ClamWind).</summary>
    private static void SettleWind(GameObject? wind, string? clamState) {
        if (!wind || !ClamWind.Follows()) return;
        foreach (var fsm in wind.GetComponents<PlayMakerFSM>()) {
            if (fsm.FsmName == ClamWind.Script && ClamWind.Tell(clamState, fsm.ActiveStateName) is { } told) fsm.SendEvent(told);
        }
    }

    /// <param name="hostFsmData">Dictionary mapping FSM index to data.</param>
    public void UpdateHostFsmData(Dictionary<byte, EntityHostFsmData> hostFsmData) {
        foreach (var (fsmIndex, data) in hostFsmData) {
            if (_fsms.Host.Count <= fsmIndex) {
                //Logger.Warn($"Tried to update host FSM data for unknown FSM index: {fsmIndex}");
                continue;
            }

            if (_fsms.Client == null || _fsms.Client.Count <= fsmIndex || _fsms.Client[fsmIndex] == null) {
                continue;
            }

            KeepFound(_fsms.Client[fsmIndex]);
            var hostFsm = _fsms.Host[fsmIndex];
            var snapshot = _fsmSnapshots[fsmIndex];

            if (data.Types.Contains(EntityHostFsmData.Type.State)) {
                var states = hostFsm.FsmStates;
                if (states.Length <= data.CurrentState) {
                    //Logger.Warn($"Tried to update host FSM state for unknown state index: {data.CurrentState}");
                } else {
                    var stateName = states[data.CurrentState].Name;

                    if (Type == EntityType.CogworkDancers && hostFsm.FsmName == "Control")
                        DanceArena.OnState(Object.Host, Object.Client, snapshot.CurrentState, stateName);
                    snapshot.CurrentState = stateName;
                    var learnedBefore = snapshot.StateSent;
                    snapshot.StateSent = true;
                    SettleWind(_wind, stateName);

                    // Also propagate this state change to the EntityFsmActions class with the client FSM for the
                    // same index
                    EntityFsmActions.RegisterStateChange(_fsms.Client[fsmIndex].Fsm, stateName);
                    // (coop) a copy made after the scene host's silk spawned shows it once it learns of the state
                    // that has it out (LateSilk): whoever enters a praying Pilgrim's room second saw no strands
                    if (LateSilk.Spawns()) EntityFsmActions.ShowLateSilk(_fsms.Client[fsmIndex].Fsm, stateName);
                    // (coop) and the state's in-state particles a late copy never got the play of (LateEffects)
                    if (LateEffects.Plays()) EntityFsmActions.PlayLateEffects(_fsms.Client[fsmIndex].Fsm, stateName);
                    // (coop, 0.7.4) and, on the first state it learns, the box switches it came too late for (LateBoxes)
                    if (LateBoxes.Follows()) EntityFsmActions.TakeLateBoxes(_fsms.Client[fsmIndex].Fsm, stateName, learnedBefore);
                }
            }

            var clientFsm = _fsms.Client[fsmIndex];

            if (data.Types.Contains(EntityHostFsmData.Type.Floats)) {
                foreach (var (index, val) in data.Floats) {
                    if (index < hostFsm.FsmVariables.FloatVariables.Length) {
                        hostFsm.FsmVariables.FloatVariables[index].Value = val;
                        snapshot.Floats[index] = val;
                    }

                    if (index < clientFsm.FsmVariables.FloatVariables.Length) {
                        clientFsm.FsmVariables.FloatVariables[index].Value = val;
                    }
                }
            }

            if (data.Types.Contains(EntityHostFsmData.Type.Ints)) {
                foreach (var (index, val) in data.Ints) {
                    if (index < hostFsm.FsmVariables.IntVariables.Length) {
                        hostFsm.FsmVariables.IntVariables[index].Value = val;
                        snapshot.Ints[index] = val;
                    }

                    if (index < clientFsm.FsmVariables.IntVariables.Length) {
                        clientFsm.FsmVariables.IntVariables[index].Value = val;
                    }
                }
            }

            if (data.Types.Contains(EntityHostFsmData.Type.Bools)) {
                foreach (var (index, val) in data.Bools) {
                    if (index < hostFsm.FsmVariables.BoolVariables.Length) {
                        hostFsm.FsmVariables.BoolVariables[index].Value = val;
                        snapshot.Bools[index] = val;
                    }

                    if (index < clientFsm.FsmVariables.BoolVariables.Length) {
                        clientFsm.FsmVariables.BoolVariables[index].Value = val;
                    }
                }
            }

            if (data.Types.Contains(EntityHostFsmData.Type.Strings)) {
                foreach (var (index, val) in data.Strings) {
                    if (index < hostFsm.FsmVariables.StringVariables.Length) {
                        hostFsm.FsmVariables.StringVariables[index].Value = val;
                        snapshot.Strings[index] = val;
                    }

                    if (index < clientFsm.FsmVariables.StringVariables.Length) {
                        clientFsm.FsmVariables.StringVariables[index].Value = val;
                    }
                }
            }

            if (data.Types.Contains(EntityHostFsmData.Type.Vector2s)) {
                foreach (var (index, val) in data.Vec2s) {
                    if (index < hostFsm.FsmVariables.Vector2Variables.Length) {
                        hostFsm.FsmVariables.Vector2Variables[index].Value = (Vector2) val;
                        snapshot.Vector2s[index] = (Vector2) val;
                    }

                    if (index < clientFsm.FsmVariables.Vector2Variables.Length) {
                        clientFsm.FsmVariables.Vector2Variables[index].Value = (Vector2) val;
                    }
                }
            }

            if (data.Types.Contains(EntityHostFsmData.Type.Vector3s)) {
                foreach (var (index, val) in data.Vec3s) {
                    if (index < hostFsm.FsmVariables.Vector3Variables.Length) {
                        hostFsm.FsmVariables.Vector3Variables[index].Value = (Vector3) val;
                        snapshot.Vector3s[index] = (Vector3) val;
                    }

                    if (index < clientFsm.FsmVariables.Vector3Variables.Length) {
                        clientFsm.FsmVariables.Vector3Variables[index].Value = (Vector3) val;
                    }
                }
            }
        }
    }

    /// <summary>
    /// (coop) Scene host, once the enemy's object is gone: what it threw flies on in the other games. An enemy's object is
    /// destroyed at its death (a Spine Floater's, right after its burst lets its spines go), and the thrown component,
    /// updated with the others, stopped sending them, so the friend's spines went their own way (1.6 and 24 units from
    /// the host's a second later).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void FliesOn() => Thrown?.OnUpdate();

    /// <summary>
    /// Destroys the entity.
    /// </summary>
    public void Destroy() {
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdate;
        MonoBehaviourUtil.OnFrameEnding -= OnFrameEnding;
        MonoBehaviourUtil.Instance.OnFixedUpdateEvent -= OnFixedUpdate;
        LetGoBones();
        // (coop) by reference: on a room change the original is already destroyed, and Unity's != null would keep its
        // entry (and this whole Entity) in CopyPresses for the rest of the session
        if (!ReferenceEquals(Object.Host, null)) CopyPresses.Stop(Object.Host);
        if (!ReferenceEquals(Object.Host, null)) PropHits.Stop(Object.Host);

        if (_hostWalker != null) {
            if (_onWalking != null) _hostWalker.OnWalking?.RemoveListener(_onWalking);
            if (_onRunning != null) _hostWalker.OnRunning?.RemoveListener(_onRunning);
        }

        _spriteAnimatorPlayHook?.Dispose();
        _spriteAnimatorPlayHook = null;

        _objectPoolRecycleHook?.Dispose();
        _objectPoolRecycleHook = null;
        Forget(Animated, _animator?.Host);
        Forget(Animated, _animator?.Client);
        Forget(CopyObjects, Object.Client);
        Forget(HeldHosts, Object.Host);  // also one destroyed before its scene host was known (its own hook stayed on)

        foreach (var component in _components.Values.Distinct()) {
            component.Destroy();
        }

        GamePatcher.OnEntityDestroyed(Object.Host);
        GamePatcher.OnEntityDestroyed(Object.Client);
    }

    /// <summary>
    /// Get the list of client FSMs.
    /// </summary>
    /// <returns>A list containing the client FSM instances.</returns>
    public List<PlayMakerFSM> GetClientFsms() {
        return _fsms.Client;
    }
}
