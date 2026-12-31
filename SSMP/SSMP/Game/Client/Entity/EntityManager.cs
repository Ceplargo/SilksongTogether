using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SSMP.Util;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Game.Client.Entity.Action;
using SSMP.Game.Client.Entity.Component;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using MonoMod.RuntimeDetour;
using UnityEngine;
using UnityEngine.SceneManagement;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

#pragma warning disable CS8604 // Possible null reference argument.
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
#pragma warning disable CS0618 // Type or member is obsolete

namespace SSMP.Game.Client.Entity;

/// <summary>
/// Manager class that handles entity creation, updating, networking and destruction.
/// </summary>
internal class EntityManager {
    /// <summary>
    /// The net client for networking.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// Dictionary mapping entity IDs to their respective entity instances.
    /// </summary>
    private readonly Dictionary<ushort, Entity> _entities;

    private readonly List<EntitySpawnDetails> _startupSpawns = [];

    /// <summary>
    /// Latest buffered unreliable update for each entity, waiting on entity registration or role assignment.
    /// </summary>
    private readonly Dictionary<ushort, EntityUpdate> _pendingEntityUpdates;

    /// <summary>
    /// Buffered reliable updates waiting on entity registration or role assignment, (coop) each with when it was
    /// first buffered (LateSpawns).
    /// </summary>
    private readonly Queue<(ReliableEntityUpdate Update, bool AlreadyInScene, float Since)> _pendingReliableUpdates;

    /// <summary>
    /// Maximum reliable updates that can be buffered because packet collections encode their item count as a ushort.
    /// </summary>
    private const int MaxPendingReliableUpdates = ushort.MaxValue;

    /// <summary>
    /// (coop) The rest of a reliable update that waits for the next frame with its death (Entity.UpdateData), and its
    /// entity's updates behind it, in order, each with the frame it waits from.
    /// </summary>
    private readonly List<(ReliableEntityUpdate Update, bool AlreadyInScene, int Frame)> _held = [];

    /// <summary>
    /// Detour hook for intercepting FSM queries targeting inactive game objects.
    /// </summary>
    private Hook? _findGameObjectHook;

    /// <summary>(coop, 0.5.1 enemies A) The GameManager whose UnloadingLevel starts LeaveWindow.</summary>
    private global::GameManager? _unloadHooked;

    // Both flags are set together in InitializeSceneHost / InitializeSceneClient.
    public bool IsSceneHost { get; private set; }

    /// <summary>
    /// Raised with the new value each time the scene role is set, after the entities follow it.
    /// </summary>
    public event Action<bool>? SceneHostChangedEvent;

    /// <summary>
    /// Whether the client's role (host vs client) has been determined for the current scene.
    /// </summary>
    private bool _sceneRoleDetermined;

    // (coop, 0.7 hits) the scene host epoch this game last learned: an entity loaded late as host stamps with it
    private uint _sceneHostEpoch;

    /// <summary>(coop, 0.6) <see cref="_sceneRoleDetermined"/>, for a Black Thread roll's hold (ThreadedRolls).</summary>
    public bool SceneRoleDetermined => _sceneRoleDetermined;

    /// <summary>
    /// Gets all currently registered active entities.
    /// </summary>
    public Dictionary<ushort, Entity>.ValueCollection ActiveEntities => _entities.Values;

    public EntityManager(NetClient netClient) {
        _netClient = netClient;
        _entities = new Dictionary<ushort, Entity>();
        _pendingEntityUpdates = new Dictionary<ushort, EntityUpdate>();
        _pendingReliableUpdates = new Queue<(ReliableEntityUpdate, bool, float)>();
    }

    /// <summary>
    /// Initialize the entity manager by initializing the processor and action hooks.
    /// </summary>
    public void Initialize() {
        EntityProcessor.Initialize(_entities, _netClient);
    }

    /// <summary>
    /// Register the hooks for entity-related operations.
    /// </summary>
    public void RegisterHooks() {
        FsmActionHooks.RegisterHooks();
        MusicComponent.RegisterHooks();
        // (coop, 0.3.23) a room's random child pick leaves out SSMP's copies (Crawl_03's Crypt Worms)
        RandomChildPicks.Register();
        // (coop, 0.7.4) a script that waits for its enemies' deaths counts none that died in the room's game
        DeadChildren.Register();
        CopyParents.Register();
        OffscreenCrew.Register();
        CrewRebuild.Register(this);
        UnlistedLog.Register();
        // (coop, 0.7 looks) Silk Boss's Rubble Fields drop their boulders alike in every game
        SilkRubble.Register();

        EntityFsmActions.EntitySpawnEvent += OnGameObjectSpawned;
        Entity.BeastCountsFlies += SettleBeastFlies;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnSceneChanged;

        _findGameObjectHook = new Hook(
            typeof(FindGameObject).GetMethod(
                nameof(FindGameObject.OnEnter),
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            ),
            OnFindGameObject
        );
    }

    /// <summary>
    /// Deregister the hooks for entity-related operations.
    /// </summary>
    public void DeregisterHooks() {
        FsmActionHooks.DeregisterHooks();
        MusicComponent.DeregisterHooks();
        RandomChildPicks.Deregister();
        DeadChildren.Deregister();
        CopyParents.Deregister();
        OffscreenCrew.Deregister();
        CrewRebuild.Deregister();
        UnlistedLog.Deregister();
        SilkRubble.Deregister();

        EntityFsmActions.EntitySpawnEvent -= OnGameObjectSpawned;
        Entity.BeastCountsFlies -= SettleBeastFlies;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnSceneChanged;
        if (_unloadHooked != null) _unloadHooked.UnloadingLevel -= OnUnloadingLevel;
        _unloadHooked = null;

        _findGameObjectHook?.Dispose();
        _findGameObjectHook = null;

        ClearEntities();
    }

    /// <summary>
    /// Initializes the entity manager if we are the scene host.
    /// </summary>
    public void InitializeSceneHost(uint sceneHostEpoch = 0) {
        Logger.Info($"We are scene host, releasing control of all registered entities (epoch {sceneHostEpoch})");
        IsSceneHost = true;
        _sceneHostEpoch = sceneHostEpoch;
        foreach (var entity in _entities.Values) entity.InitializeHost(sceneHostEpoch);
        _sceneRoleDetermined = true;
        ResolveStartupSpawns();
        DrainPendingUpdates();
        RaiseSceneHostChanged();
    }

    /// <summary>
    /// Initializes the entity manager if we are a scene client.
    /// </summary>
    public void InitializeSceneClient(uint sceneHostEpoch = 0) {
        Logger.Info($"We are scene client, taking control of all registered entities (epoch {sceneHostEpoch})");
        IsSceneHost = false;
        _sceneHostEpoch = sceneHostEpoch;
        foreach (var entity in _entities.Values) entity.InitializeClient(sceneHostEpoch);
        _sceneRoleDetermined = true;
        ResolveStartupSpawns();
        DrainPendingUpdates();
        RaiseSceneHostChanged();
    }

    /// <summary>
    /// Updates the entity manager if we become the scene host.
    /// </summary>
    public void BecomeSceneHost(uint sceneHostEpoch = 0) {
        Logger.Info($"Becoming scene host (epoch {sceneHostEpoch})");
        IsSceneHost = true;
        _sceneHostEpoch = sceneHostEpoch;
        // (coop, 0.7.1 hits) over a copy: a takeover reports what its entered states create (TakeoverStates.
        // ReportsSpawnAtTakeover), which registers that spawn here mid-loop; over the dictionary itself that threw, and
        // every entity after it stayed a copy (Song_17's pilgrims stood still; NOTES 3141)
        foreach (var (id, entity) in _entities.ToList()) {
            // (coop) one entity's throw must not stop the takeover of the rest (and the retarget and the event below)
            try {
                entity.MakeHost(sceneHostEpoch);
            } catch (Exception e) {
                var name = entity.Object.Client != null ? entity.Object.Client.name
                    : entity.Object.Host != null ? entity.Object.Host.name : "both gone";
                Logger.Error($"Entity {id} ({entity.Type}, '{name}') could not be made host: {e.GetType().Name}: {e.Message}");
            }
        }

        WireTinies();

        // Immediately refresh targeting fields for all active enemies
        GamePatcher.ForceImmediateRetarget();
        RaiseSceneHostChanged();
    }

    /// <summary>
    /// (coop, 0.7.3) Gives each Maestro of a room taken over his three Tinies (MaestroTinies): his Fly 1 to 3, then his own
    /// Init's steps that link them, which are no copied actions. One he has from an earlier run of the room stays his.
    /// </summary>
    private void WireTinies() {
        if (!MaestroTinies.Wires()) return;
        PlayMakerFSM? Control(Entity e) => e.Object.Host != null ? FSMUtility.LocateMyFSM(e.Object.Host, "Control") : null;
        (float, float) Place(PlayMakerFSM f) => (f.transform.position.x, f.transform.position.y);
        FsmGameObject Fly(PlayMakerFSM maestro, int i) => maestro.FsmVariables.FindFsmGameObject($"Fly {i + 1}");

        var maestros = _entities.Values.Where(e => e.Type == EntityType.Maestro).Select(Control)
            .Where(f => f != null && !f.GetComponent<HealthManager>().isDead && Fly(f, 0).Value == null).ToList();
        if (maestros.Count == 0) return;
        // one a dead Maestro left behind flies off
        var tinies = _entities.Values.Where(e => e.Type == EntityType.SongAutomatonTiny).Select(Control)
            .Where(f => f != null && f.FsmVariables.FindFsmGameObject("Maestro").Value == null &&
                        !f.FsmVariables.FindFsmBool("Maestro Dead").Value).ToList();
        var dealt = MaestroTinies.Deal(maestros.Select(f => Place(f!)).ToList(), tinies.Select(f => Place(f!)).ToList());
        for (var m = 0; m < maestros.Count; m++) {
            var maestro = maestros[m]!;
            var his = tinies.Where((_, t) => dealt[t] == m).ToList();
            for (var i = 0; i < his.Count; i++) Fly(maestro, i).Value = his[i]!.gameObject;
            foreach (var step in maestro.FsmStates.First(s => s.Name == "Init").Actions) {
                if (step.Enabled && (step is CreateEmptyObject or SetFsmGameObject or SetFsmFloat or SetFsmVector3 ||
                                     step is SetParent { gameObject.GameObject.Name: { } name } && name.StartsWith("Fly "))) step.OnEnter();
            }

            var dead = maestro.FsmVariables.FindFsmGameObject("Dead Flies").Value.transform;
            foreach (var tiny in his.Where(f => MaestroTinies.WaitsDead(f!.ActiveStateName))) tiny!.transform.SetParent(dead);
            Logger.Info($"(coop) takeover of {maestro.name}: {his.Count} Tinies his, {dead.childCount} of them dead");
        }
    }

    private void RaiseSceneHostChanged() {
        try {
            SceneHostChangedEvent?.Invoke(IsSceneHost);
        } catch (Exception e) {
            Logger.Warn($"Exception thrown while invoking SceneHostChanged event:\n{e}");
        }
    }

    /// <summary>
    /// Attempts to spawn a networked entity. No-ops if the ID is already registered (assumed spawned by action).
    /// </summary>
    public void SpawnEntity(ushort id, EntityType spawningType, EntityType spawnedType) {
        Logger.Info($"Trying to spawn entity with ID {id} with types: {spawningType}, {spawnedType}");

        if (_entities.ContainsKey(id)) {
            Logger.Info($"  Entity with ID {id} already exists, assuming it has been spawned by action");
            return;
        }

        // Any entity of the same type works as a template - FSMs and components are identical across instances.
        var templateEntity = _entities.Values.FirstOrDefault(e => e.Type == spawningType);
        var room = EntitySpawnRules.MadeByRoom(spawnedType)
            ? Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)
                .FirstOrDefault(f => f.FsmName == EntitySpawnRules.MazeFsm)
            : null;
        if (templateEntity == null && room == null) {
            Logger.Warn("Could not find entity with same type for spawning");
            return;
        }

        var spawnedObject = EntitySpawner.SpawnEntityGameObject(
            spawningType,
            spawnedType,
            room != null ? room.gameObject : templateEntity!.Object.Client,
            room != null ? [] : templateEntity!.GetClientFsms()
        );
        // as the maze's own Set Wraiths does: a Wraith finds its places, and whether it comes back, by its parent
        if (room != null) spawnedObject.transform.SetParent(room.transform);

        var processor = new EntityProcessor {
            GameObject = spawnedObject,
            IsSceneHost = IsSceneHost,
            IsSceneHostDetermined = _sceneRoleDetermined,
            SceneHostEpoch = _sceneHostEpoch,
            LateLoad = true,
            SpawnedId = id
        }.Process();

        if (!processor.Success) {
            Logger.Warn($"Could not process game object of spawned entity: {spawnedObject.name}");
        } else {
            processor.Entities[0].LetOut = spawningType == EntityType.GargantGloom;
        }
    }

    /// <summary>
    /// Applies an unreliable entity update (position, scale, animation).
    /// Returns false and buffers the update if the entity isn't ready yet.
    /// </summary>
    public bool HandleEntityUpdate(EntityUpdate update, bool alreadyInSceneUpdate = false) {
        // Scene host owns entity state; updates from peers are ignored.
        if (IsSceneHost) return true;

        if (!_entities.TryGetValue(update.Id, out var entity) || !_sceneRoleDetermined) {
            BufferEntityUpdate(update);
            return false;
        }

        if (update.UpdateTypes.Contains(EntityUpdateType.Position)) {
            entity.UpdatePosition(update.Position);
        }

        if (update.UpdateTypes.Contains(EntityUpdateType.Scale)) {
            entity.UpdateScale(update.Scale);
        }

        if (update.UpdateTypes.Contains(EntityUpdateType.Animation)) {
            entity.UpdateAnimation(
                update.AnimationId,
                (tk2dSpriteAnimationClip.WrapMode) update.AnimationWrapMode,
                alreadyInSceneUpdate,
                update.AnimationEpoch,
                update.AnimationOrder
            );
        }

        return true;
    }

    /// <summary>
    /// Applies a reliable entity update (active state, host FSM data, generic data).
    /// Returns false and buffers the update if the entity isn't ready yet.
    /// </summary>
    /// <param name="since">(coop) When a buffered update was first buffered; null for one that arrives now.</param>
    public bool HandleReliableEntityUpdate(
        ReliableEntityUpdate update,
        bool alreadyInSceneUpdate = false,
        float? since = null
    ) {
        if (!_entities.TryGetValue(update.Id, out var entity) || !_sceneRoleDetermined) {
            if (_pendingReliableUpdates.Count >= MaxPendingReliableUpdates) {
                Logger.Error(
                    $"Could not buffer reliable entity update for unknown or undetermined entity {update.Id}: " +
                    $"pending limit of {MaxPendingReliableUpdates} reached; rejecting update"
                );
                return true;
            }

            // (coop) with whether it is the room's stored state: replayed as a live one, a late arrival whose boss
            // registers later (a boss scene loads after the room) spawned copies of what had ended (CopiesLate)
            _pendingReliableUpdates.Enqueue((update, alreadyInSceneUpdate, since ?? Time.unscaledTime));
            return false;
        }

        // (coop) an update behind a death that waits a frame waits with it, in order
        if (_held.Count > 0) {
            var ahead = _held.FindLastIndex(h => h.Update.Id == update.Id);
            if (ahead >= 0) {
                _held.Add((update, alreadyInSceneUpdate, _held[ahead].Frame));
                return false;
            }
        }

        // (coop, 0.7.4) an airship's pirate made anew, or another game asking for it (CrewRebuild)
        if (update.UpdateTypes.Contains(EntityUpdateType.Data) &&
            update.GenericData.Find(data => data.Type == EntityComponentType.Anew) is { } anew) {
            update.GenericData.Remove(anew);
            var made = anew.Packet.ReadBool();
            if (made == IsSceneHost) return true;  // another game's question, or one from before a takeover
            if (IsSceneHost) CrewRebuild.Asked(entity);
            else CrewRebuild.Follow(entity);
            if (!_entities.TryGetValue(update.Id, out entity)) return true;
        }

        // Death effects must read visibility before this same packet hides the copy.
        var hideAfterDeath = !IsSceneHost && update.UpdateTypes.Contains(EntityUpdateType.Active) &&
                             update.UpdateTypes.Contains(EntityUpdateType.Data) &&
                             DeathOrder.FinishesDeathBeforeHide(update.IsActive,
                                 update.GenericData.Any(data => data.Type == EntityComponentType.Death));

        // Active state and host FSM are driven by the scene host; clients are consumers only.
        if (!IsSceneHost) {
            if (update.UpdateTypes.Contains(EntityUpdateType.Active) && !hideAfterDeath &&
                entity.TakesActive(update.IsActive, update.ActiveEpoch, update.ActiveNumber))
                entity.UpdateIsActive(update.IsActive);

            if (update.UpdateTypes.Contains(EntityUpdateType.HostFsm))
                entity.UpdateHostFsmData(update.HostFsmData);
        }

        if (update.UpdateTypes.Contains(EntityUpdateType.Data)) {
            // (coop) an update that waited seconds for its entity replays no followed throws (LateSpawns)
            var late = since is { } at && LateSpawns.Late(Time.unscaledTime - at);
            var waits = entity.UpdateData(update.GenericData, alreadyInSceneUpdate, late);
            if (waits >= 0) {
                // (coop) the rest waits for the next frame with its death and hide; what was applied comes out
                update.GenericData.RemoveRange(0, waits);
                update.UpdateTypes.Remove(EntityUpdateType.HostFsm);
                if (!hideAfterDeath) update.UpdateTypes.Remove(EntityUpdateType.Active);
                _held.Add((update, alreadyInSceneUpdate, Time.frameCount));
                ThreadUtil.RunActionOnMainThread(ApplyHeld);
                return false;
            }
        }

        if (hideAfterDeath && entity.TakesActive(false, update.ActiveEpoch, update.ActiveNumber))
            entity.UpdateIsActive(false);

        return true;
    }

    /// <summary>
    /// (coop) Applies the held updates whose frame has passed, in order; the others wait for the next frame.
    /// </summary>
    private void ApplyHeld() {
        var frame = Time.frameCount;
        var due = _held.FindAll(h => h.Frame < frame);
        _held.RemoveAll(h => h.Frame < frame);
        if (_held.Count > 0) ThreadUtil.RunActionOnMainThread(ApplyHeld);
        foreach (var (update, alreadyInScene, _) in due) {
            if (HandleReliableEntityUpdate(update, alreadyInScene)) ReleaseUpdate(update);
        }
    }

    /// <summary>
    /// Callback method for when the scene changes. Will clear existing entities and start checking for
    /// new entities.
    /// </summary>
    /// <param name="oldScene">The old scene.</param>
    /// <param name="newScene">The new scene.</param>
    private void OnSceneChanged(Scene oldScene, Scene newScene) {
        // (coop, 0.5.1 enemies A) the leave's window, printed: the project asks to hear of one past about 1 s
        // (real time: the room's load is one long frame, which Time.unscaledTime leaves out)
        if (LeaveWindow.End(Time.realtimeSinceStartup) is { } left) {
            Logger.Info($"Left the room {left:F2} s after its unload began (inactive kept home)");
        }
        HookUnload();
        Logger.Info("Scene changed, clearing registered entities");
        ClearEntities();
        Component.ThrownComponent.ForgetsCopies(); // (Hits, NOTES 2395) the room's copy sets with its entities
        PropHits.Forget(); // (0.7.1 sounds A) and its throws' and stage objects' senders

        if (!_netClient.IsConnected) return;

        _sceneRoleDetermined = false;
        FindEntitiesInScene(newScene, lateLoad: false);
        DrainPendingUpdates();
        // after FsmActionHooks' own scene change, which forgets every callback
        if (newScene.name.StartsWith("Dust_Maze_")) {
            FsmActionHooks.RegisterFsmStateActionType(typeof(CreateObject), OnMazeCreated);
        }
    }

    /// <summary>(coop, 0.7.3) The maze made a Wraith (EntitySpawnRules.SpawnsMazeWraiths).</summary>
    private void OnMazeCreated(FsmStateAction action) {
        if (action.Fsm?.Name != EntitySpawnRules.MazeFsm || !EntitySpawnRules.SpawnsMazeWraiths() ||
            ((CreateObject) action).storeObject?.Value is not { } made ||
            !EntitySpawnRules.SpawnsObject(EntityType.Wraith, made.name)) return;
        if (_sceneRoleDetermined && !IsSceneHost) {
            Object.Destroy(made);  // the scene host's come as spawns
            return;
        }

        OnGameObjectSpawned(new EntitySpawnDetails {
            Type = EntitySpawnType.FsmAction,
            Action = action,
            GameObject = made
        });
    }

    /// <summary>
    /// (coop, 0.5.1 enemies A) Hooks GameManager.UnloadingLevel once per GameManager (it lives across rooms).
    /// </summary>
    private void HookUnload() {
        var gm = global::GameManager.instance;
        if (gm == null || gm == _unloadHooked) return;
        if (_unloadHooked != null) _unloadHooked.UnloadingLevel -= OnUnloadingLevel;
        _unloadHooked = gm;
        gm.UnloadingLevel += OnUnloadingLevel;
    }

    /// <summary>(coop, 0.5.1 enemies A) This game starts leaving its room (LeaveWindow).</summary>
    private static void OnUnloadingLevel() {
        if (!LeaveWindow.Leaving) Logger.Info("Leaving the room: its enemies' inactive kept home until the scene change");
        LeaveWindow.Begin(Time.realtimeSinceStartup);
    }

    /// <summary>
    /// Callback method for when a scene is loaded.
    /// </summary>
    /// <param name="scene">The scene that is loaded.</param>
    /// <param name="mode">The load scene mode.</param>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
        var activeScene = SceneManager.GetActiveScene().name;

        // Boss/boss-defeated scenes share a name prefix with the base scene; skip unrelated additively-loaded scenes.
        // (coop) and the room a move goes to, which can share it too (Shellwood_11b_Memory): it registers once active
        var gm = global::GameManager.SilentInstance;
        var moveTarget = gm != null && gm.IsInSceneTransition ? gm.nextSceneName : null;
        if (!RoomParts.IsPart(scene.name, activeScene, moveTarget)) {
            if (moveTarget == scene.name && scene.name.StartsWith(activeScene)) {
                Logger.Info($"Scene {scene.name} loaded as the move's target, not a part of {activeScene}");
            }
            return;
        }

        Logger.Info($"Additional scene loaded ({scene.name}), looking for entities (a part of {activeScene}; " +
                    $"the move's target: {moveTarget ?? "none"})");
        FindEntitiesInScene(scene, lateLoad: true);
        DrainPendingUpdates();
    }

    /// <summary>
    /// Find entities to register in the given scene.
    /// </summary>
    /// <param name="scene">The scene to find entities in.</param>
    /// <param name="lateLoad">Whether this scene was loaded late.</param>
    private void FindEntitiesInScene(Scene scene, bool lateLoad) {
        var objects = CollectEntityCandidates(scene);

        foreach (var obj in objects) {
            new EntityProcessor {
                GameObject = obj,
                IsSceneHost = IsSceneHost,
                IsSceneHostDetermined = _sceneRoleDetermined,
                SceneHostEpoch = _sceneHostEpoch,
                LateLoad = lateLoad,
                UseStableSceneId = true
            }.Process();
        }

        CrewRebuild.Learn();
    }

    /// <summary>(coop, 0.7.4) That entity's name for a log line.</summary>
    internal string NameOf(ushort id) => _entities.TryGetValue(id, out var entity) && entity.Object.Host != null
        ? entity.Object.Host.name : "?";

    /// <summary>(coop, 0.7.4) The enemy whose original this is, also one the game has destroyed, or null.</summary>
    internal Entity? EntityOf(GameObject? original) => ReferenceEquals(original, null)
        ? null
        : _entities.Values.FirstOrDefault(e => ReferenceEquals(e.Object.Host, original));

    /// <summary>
    /// (coop, 0.7.4) A new object takes over the number of an enemy that died (CrewRebuild). The scene host says so in the
    /// same update as the new one's first states, so the server and the other games start it from nothing.
    /// </summary>
    internal void Renew(Entity dead, GameObject made) {
        if (IsSceneHost) dead.SendsAnew(true);
        var (original, copy) = (dead.Object.Host, dead.Object.Client);
        var thrown = dead.Thrown;
        if (thrown != null) thrown.HandsThrown = CrewRebuild.KeepsThrown();
        dead.Destroy();
        _entities.Remove(dead.Id);
        if (original != null) Object.Destroy(original);
        if (copy != null) Object.Destroy(copy);
        var renewed = new EntityProcessor {
            GameObject = made,
            IsSceneHost = IsSceneHost,
            IsSceneHostDetermined = _sceneRoleDetermined,
            SceneHostEpoch = _sceneHostEpoch,
            LateLoad = true,
            SpawnedId = dead.Id
        }.Process();
        if (thrown is { HandsThrown: true }) {
            if (renewed.Success && renewed.Entities[0].Thrown is { } its) its.TakesThrown(thrown);
            else thrown.LetsCopiesGo();
        }

        if (renewed.Success && IsSceneHost) renewed.Entities[0].SendsFsmWhole();  // its FSMs ran before this
    }

    /// <summary>
    /// Gathers all GameObjects in the scene that are candidates for entity registration.
    /// Handles EnemyDeathEffects owners and several component-driven object types
    /// (Climber, Walker, BigCentipede, CameraLockArea, DreamPlatform).
    /// </summary>
    private static IEnumerable<GameObject> CollectEntityCandidates(Scene scene) {
        if (WakesHiddenMakers()) PreMakeHidden(scene);

        // (coop) the room's own objects only: a scan of every loaded object grows with the game's GlobalPool (SceneScan)
        var roots = SceneScan.SceneOnly() && scene.isLoaded ? scene.GetRootGameObjects() : null;

        T[] All<T>(bool hidden) where T : UnityEngine.Component => roots == null
            ? Object.FindObjectsOfType<T>(hidden)
            : roots.SelectMany(r => r.GetComponentsInChildren<T>(true))
                   .Where(c => hidden || c.gameObject.activeInHierarchy).ToArray();

        var fromDeathEffects = All<EnemyDeathEffects>(false)
                                     .Where(e => e.gameObject.scene == scene)
                                     .SelectMany(ExpandDeathEffects);

        var fromFsms = All<PlayMakerFSM>(true)
                             .Where(fsm => fsm.gameObject.scene == scene)
                             .Select(fsm => fsm.gameObject);

        var fromComponents = new[] {
            All<Climber>(true).Select(c => c.gameObject),
            All<Walker>(true).Select(c => c.gameObject),
            All<BigCentipede>(true).Select(c => c.gameObject),
            All<CameraLockArea>(true).Select(c => c.gameObject),
            All<DreamPlatform>(true).Select(c => c.gameObject),
            FlockCopies.TracksFlockCopies()
                ? All<FlockFlyer>(true).Select(c => c.gameObject)
                : Enumerable.Empty<GameObject>(),
        }.SelectMany(x => x);

        return fromDeathEffects
               // Expand each object to itself and all children
               .Concat(fromFsms)
               .SelectMany(obj => obj == null ? [] : obj.GetChildren().Prepend(obj))
               .Concat(fromComponents)
               .Where(obj => obj.scene == scene && !IsCorpseObject(obj))
               .Distinct();
    }

    private static readonly FieldInfo PreMadePrefab =
        typeof(PreInstantiateGameObject).GetField("prefab", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly MethodInfo SetPreMade =
        typeof(PreInstantiateGameObject).GetProperty(nameof(PreInstantiateGameObject.InstantiatedGameObject))!.GetSetMethod(true)!;

    /// <summary>
    /// (coop, 0.3.23) An enemy whose corpse makes an object of its own (a Shellwood Goomba's corpse its Shellwood Gnat) but
    /// that waits hidden at the scan (Shellwood_01's two under Black Thread States/Normal World) made its corpse and the
    /// corpse its gnat only when it woke, after the scan, in the scene host's game alone: the other games hide the original
    /// first, so it never wakes there. That gnat had no id and the others never saw it (gnat_ids). Its corpse and the
    /// corpse's object are made now, as the game makes them when it wakes, in each game, so the scan gives the object the
    /// same id everywhere; the prefab is cleared so the corpse's own Awake keeps that object.
    /// </summary>
    private static void PreMakeHidden(Scene scene) {
        if (!scene.isLoaded) return;
        foreach (var effects in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDeathEffects>(true))) {
            if (effects.gameObject.activeInHierarchy || !effects.CorpsePrefab
                || !effects.CorpsePrefab.GetComponentInChildren<PreInstantiateGameObject>(true)) continue;
            try {
                effects.PreInstantiate();
            } catch (Exception) {
                continue;  // as ExpandDeathEffects: a PersonalObjectPool corpse cannot be made this early
            }

            foreach (var pre in effects.GetComponentsInChildren<PreInstantiateGameObject>(true)) {
                if (pre.InstantiatedGameObject || PreMadePrefab.GetValue(pre) is not GameObject prefab || !prefab) continue;
                var made = Object.Instantiate(prefab);
                made.SetActive(false);
                SetPreMade.Invoke(pre, [made]);
                PreMadePrefab.SetValue(pre, null);
            }
        }
    }

    /// <summary>(coop) Not inlined: gnat_ids' twin skips it, which gives false (a hidden maker's gnat is made late).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool WakesHiddenMakers() => true;

    private static bool IsCorpseObject(GameObject gameObject) {
        return gameObject.name.StartsWith("corpse", StringComparison.OrdinalIgnoreCase) ||
               gameObject.GetComponent<Corpse>() != null ||
               gameObject.GetComponent<ActiveCorpse>() != null ||
               gameObject.GetComponent<CorpseItems>() != null ||
               gameObject.GetComponentInParent<Corpse>() != null ||
               gameObject.GetComponentInParent<ActiveCorpse>() != null ||
               gameObject.GetComponentInParent<CorpseItems>() != null;
    }

    /// <summary>
    /// Pre-instantiates death effects and returns only their owning game object as an entity candidate.
    /// </summary>
    private static IEnumerable<GameObject> ExpandDeathEffects(EnemyDeathEffects deathEffects) {
        try {
            deathEffects.PreInstantiate();
        } catch (Exception) {
            // PersonalObjectPool objects cannot be pre-instantiated this early.
        }

        return [deathEffects.gameObject];
    }

    /// <summary>
    /// Callback method for when a game object is spawned from an existing entity.
    /// </summary>
    /// <param name="details">The entity spawn details containing how the entity was spawned.</param>
    /// <returns>Whether an entity was registered from this spawn.</returns>
    private bool OnGameObjectSpawned(EntitySpawnDetails details) {
        if (_entities.Values.Any(e => e.Object.Host == details.GameObject)) {
            Logger.Debug("Spawned object was already a registered entity");
            return true;
        }

        // An entity spawn the other games cannot build stays a copy of the FSM action that spawned it, so they still
        // see it. A projectile whose name contains its enemy's ("Trobbio Bomb") matches the enemy's registry entry,
        // and as an entity spawn it failed in their games, so they saw nothing
        var letOut = details.Action is SendEventByName;  // (coop, 0.7.2) a Gloom Beast's fly (EntitySpawnRules.LetsFlyOut)
        if (EntityRegistry.TryGetEntry(details.GameObject, out var spawnedEntry)) {
            if (!EntitySpawner.CanSpawn(spawnedEntry.Type) ||
                !EntitySpawnRules.SpawnsObject(spawnedEntry.Type, details.GameObject.name,
                    details.Action?.Fsm?.GameObject?.name, letOut)) return false;
            if (EntitySpawnRules.WaitsForSceneRole(spawnedEntry.Type, _sceneRoleDetermined)) {
                _startupSpawns.Add(details);
                Logger.Debug($"Holding native startup spawn: {details.GameObject.name}");
                return true;
            }
        }

        var processor = new EntityProcessor {
            GameObject = details.GameObject,
            IsSceneHost = IsSceneHost,
            IsSceneHostDetermined = _sceneRoleDetermined,
            SceneHostEpoch = _sceneHostEpoch,
            LateLoad = true
        }.Process();

        if (!processor.Success) return false;

        if (!IsSceneHost) {
            Logger.Warn("Game object was spawned while not scene host, this shouldn't happen");
            return false;
        }

        var spawningGameObject = details.Type switch {
            EntitySpawnType.FsmAction => details.Action?.Fsm?.GameObject,
            EntitySpawnType.EnemySpawnerComponent => details.SpawningGameObject,
            _ => null
        };

        if (spawningGameObject == null) {
            Logger.Error($"Invalid EntitySpawnDetails for type: {details.Type}");
            return false;
        }

        var topLevel = processor.Entities[0];
        EntityType spawningType;
        if (EntityRegistry.TryGetEntry(spawningGameObject, out var entry)) {
            spawningType = entry.Type;
        } else if (EntitySpawnRules.MadeByRoom(topLevel.Type)) {
            spawningType = topLevel.Type;
        } else {
            Logger.Warn("Could not find registry entry for spawning type of object");
            return false;
        }

        Logger.Info(
            $"Notifying server of entity ({spawningGameObject.name}, {spawningType}) spawning entity ({details.GameObject.name}, {topLevel.Type}) with ID {topLevel.Id}"
        );
        _netClient.UpdateManager.SetEntitySpawn(topLevel.Id, spawningType, topLevel.Type);
        if (letOut) {
            topLevel.LetOut = true;
            topLevel.SendsFsmWhole();  // its FSM ran before this registration
        }

        return true;
    }

    /// <summary>
    /// (coop, 0.7.2) Brings a Gloom Beast's flies to its four, those out and those waiting in its Hatchlings folder
    /// (EntitySpawnRules.CountsFlies). A fly out is the nearest Beast's: after a takeover no game knows which let it out.
    /// </summary>
    private void SettleBeastFlies(Entity beast) {
        var beasts = _entities.Values.Where(e => e.Type == EntityType.GargantGloom && e.Object.Host != null).ToList();
        var flying = _entities.Values.Count(e => e.LetOut && e.Object.Host != null && e.Object.Host.activeInHierarchy &&
            EntitySpawnRules.FlyIsOut(Entity.ControlState(e.Object.Host), e.Object.Host.GetComponent<HealthManager>().isDead) &&
            beasts.OrderBy(b => Vector2.Distance(b.Object.Host.transform.position, e.Object.Host.transform.position)).First() == beast);

        var control = FSMUtility.LocateMyFSM(beast.Object.Host, "Control");
        var folder = control.FsmVariables.FindFsmGameObject("Hatchlings").Value.transform;
        var prefab = control.FsmStates.SelectMany(s => s.Actions).OfType<CreateObject>().First().gameObject.Value;
        folder.SetParent(null);  // as its Spawn Gloomflies does, which a taken-over Beast never ran
        var waiting = EntitySpawnRules.WaitingFlies(flying);
        if (folder.childCount != waiting) {
            Logger.Info($"(coop) {beast.Object.Host.name}: {flying} flies out, {folder.childCount} waiting, now {waiting}");
        }

        while (folder.childCount > waiting) {
            var extra = folder.GetChild(folder.childCount - 1);
            extra.SetParent(null);
            Object.Destroy(extra.gameObject);
        }

        while (folder.childCount < waiting) {
            var fly = Object.Instantiate(prefab, folder.position, Quaternion.identity);
            var own = FSMUtility.LocateMyFSM(fly, "Control").FsmVariables;
            own.FindFsmBool("Respawner").Value = true;
            own.FindFsmGameObject("Respawn Folder").Value = folder.gameObject;
            // not drawn for the frame before its Start hides it
            if (fly.TryGetComponent<MeshRenderer>(out var mesh)) mesh.enabled = false;
            fly.transform.SetParent(folder);
        }
    }

    private void ResolveStartupSpawns() {
        foreach (var spawn in _startupSpawns) {
            if (spawn.GameObject == null) continue;
            if (IsSceneHost) {
                OnGameObjectSpawned(spawn);
                // (coop, 0.4) its FSM ran before this registration (EntitySpawnRules.SendsHeldSpawnWhole)
                if (EntitySpawnRules.SendsHeldSpawnWhole()) {
                    _entities.Values.FirstOrDefault(e => e.Object.Host == spawn.GameObject)?.SendsFsmWhole();
                }
            } else {
                Object.Destroy(spawn.GameObject);
            }
        }
        _startupSpawns.Clear();
    }

    /// <summary>
    /// Replays buffered updates for entities that are now registered and whose scene role is known.
    /// Updates that still can't be applied remain owned by their respective pending store.
    /// </summary>
    private void DrainPendingUpdates() {
        var pendingEntityUpdates = _pendingEntityUpdates.Values.ToArray();
        _pendingEntityUpdates.Clear();

        foreach (var update in pendingEntityUpdates) {
            if (!HandleEntityUpdate(update)) continue;
            ReleaseUpdate(update);
        }

        // Iterate a snapshot count; newly buffered reliable updates stay in the queue.
        var count = _pendingReliableUpdates.Count;
        for (var i = 0; i < count; i++) {
            var (update, alreadyInScene, since) = _pendingReliableUpdates.Dequeue();
            if (!HandleReliableEntityUpdate(update, alreadyInScene, since)) continue;
            ReleaseUpdate(update);
        }
    }

    /// <summary>
    /// Clears all the registered entities, and resets static components.
    /// </summary>
    private void ClearEntities() {
        _startupSpawns.Clear();
        foreach (var entity in _entities.Values) entity.Destroy();
        _entities.Clear();

        foreach (var pendingUpdate in _pendingEntityUpdates.Values) {
            ReleaseUpdate(pendingUpdate);
        }

        _pendingEntityUpdates.Clear();

        foreach (var (pendingUpdate, _, _) in _pendingReliableUpdates) {
            ReleaseUpdate(pendingUpdate);
        }

        _pendingReliableUpdates.Clear();
        foreach (var (heldUpdate, _, _) in _held) {
            ReleaseUpdate(heldUpdate);
        }

        _held.Clear();
        MusicComponent.ClearInstance();
        // (coop, 0.7 sounds A, NOTES 2393) the thunk boxes' static map, which held every room's damagers
        DamageHeroComponent.ClearBoxes();
    }

    /// <summary>
    /// Buffers an unreliable update, retaining only the latest value for each update type of an entity.
    /// </summary>
    private void BufferEntityUpdate(EntityUpdate update) {
        if (!_pendingEntityUpdates.TryGetValue(update.Id, out var pending)) {
            _pendingEntityUpdates.Add(update.Id, update);
            return;
        }

        if (update.UpdateTypes.Contains(EntityUpdateType.Position)) {
            pending.UpdateTypes.Add(EntityUpdateType.Position);
            pending.Position = update.Position;
        }

        if (update.UpdateTypes.Contains(EntityUpdateType.Scale)) {
            pending.UpdateTypes.Add(EntityUpdateType.Scale);
            pending.Scale.Merge(update.Scale);
        }

        if (update.UpdateTypes.Contains(EntityUpdateType.Animation)) {
            pending.UpdateTypes.Add(EntityUpdateType.Animation);
            pending.AnimationId = update.AnimationId;
            pending.AnimationWrapMode = update.AnimationWrapMode;
            pending.AnimationEpoch = update.AnimationEpoch;
            pending.AnimationOrder = update.AnimationOrder;
        }

        ReleaseUpdate(update);
    }

    // Once an update is buffered, the pending store owns its lifetime until it is applied or discarded.
    /// <summary>
    /// Discards and returns the buffered entity update packet to the object pool.
    /// </summary>
    /// <param name="update">The update packet to release.</param>
    private static void ReleaseUpdate(BaseEntityUpdate update) {
        switch (update) {
            case EntityUpdate entityUpdate:
                ObjectPool<EntityUpdate>.Return(entityUpdate);
                break;
            case ReliableEntityUpdate reliableEntityUpdate:
                ObjectPool<ReliableEntityUpdate>.Return(reliableEntityUpdate);
                break;
        }
    }

    // Patch: intercept FindGameObject.OnEnter so that entities the system has made inactive are still findable.
    /// <summary>
    /// Detour hook for <c>FindGameObject.OnEnter</c>. Resolves inactive entities by matching their name against registered host objects.
    /// </summary>
    /// <param name="orig">The original method.</param>
    /// <param name="self">The action instance.</param>
    private void OnFindGameObject(Action<FindGameObject> orig, FindGameObject self) {
        orig(self);

        if (self.store.Value != null) return;

        // This particular FSM state finds a Roller via tag; letting our code handle it breaks Blocker Control logic.
        if (self.State.Name == "Can Roller?" && self.Fsm.Name == "Blocker Control") return;

        Logger.Debug($"OnFindGameObject, find failed: looking for '{self.objectName.Value}'");

        // Tag-based finds won't match our entities by name.
        if (self.withTag.Value != "Untagged") return;

        foreach (var entity in _entities.Values) {
            var host = entity.Object.Host;
            if (host != null && host.name == self.objectName.Value) {
                self.store.Value = host;
                Logger.Debug($"  Name matches host object of entity: ({entity.Id}, {entity.Type})");
                return;
            }
        }

        Logger.Debug("  Name did not match any entity");
    }
}
