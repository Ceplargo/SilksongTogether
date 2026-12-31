using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Networking.Client;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
// ReSharper disable NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider
// adding the 'required' modifier or declaring as nullable.
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.

namespace SSMP.Game.Client.Entity;

/// <summary>
/// Data processing class that receives a set of parameters and processing a given game object into an entity if
/// applicable. Will recursively process children of the game object as well and report success and the list of
/// entities created.
/// </summary>
internal class EntityProcessor {
    /// <summary>
    /// Reference to the dictionary of entities from the entity manager.
    /// </summary>
    private static Dictionary<ushort, Entity> _entities;

    /// <summary>
    /// The net client used to pass onto constructed entities.
    /// </summary>
    private static NetClient _netClient;

    /// <summary>
    /// The last used entity ID.
    /// </summary>
    private static ushort _lastId;

    /// <summary>
    /// The game object to process.
    /// </summary>
    public GameObject GameObject { get; init; }

    /// <summary>
    /// Whether the local client is the scene host.
    /// </summary>
    public bool IsSceneHost { get; init; }

    /// <summary>
    /// Whether the scene host is determined for this scene locally.
    /// </summary>
    public bool IsSceneHostDetermined { get; init; }

    /// <summary>(coop, 0.7 hits) The scene host epoch: a late entity's host stamps carry it, not 0, which every copy and
    /// the server's snapshot dropped as older once a later host's epoch was seen (TurnOrder).</summary>
    public uint SceneHostEpoch { get; init; }

    /// <summary>
    /// Whether the processing of this entity should happen under the assumption that was a late load of the
    /// game object.
    /// </summary>
    public bool LateLoad { get; init; }

    /// <summary>
    /// Whether IDs should be derived from stable scene object data instead of discovery order.
    /// </summary>
    public bool UseStableSceneId { get; init; }

    /// <summary>
    /// Whether the game object was spawned and should have the designated ID.
    /// </summary>
    public ushort? SpawnedId { get; init; }

    /// <summary>
    /// The list of entities that were created during the processing.
    /// </summary>
    public List<Entity> Entities { get; } = new();

    /// <summary>
    /// Whether the processing of the entity was a success.
    /// </summary>
    public bool Success => Entities.Count > 0;

    /// <summary>(coop, 0.7 sounds B) The client's average round trip in seconds, 0 before one is known.</summary>
    public static float RoundTripS => _netClient != null ? _netClient.UpdateManager.AverageRtt / 1000f : 0f;

    /// <summary>(coop, 0.7 sounds A) The time between SSMP's sends now, in seconds (17 ms, 50 ms when congested).</summary>
    public static float SendIntervalS => _netClient != null ? _netClient.UpdateManager.CurrentSendRate / 1000f : 0f;

    /// <summary>
    /// Initialize the entity processor with a reference to the entity dict and the net client.
    /// </summary>
    /// <param name="entities">A reference to the dictionary of entities from the entity manager.</param>
    /// <param name="netClient">The net client instance to pass onto constructed entities.</param>
    public static void Initialize(Dictionary<ushort, Entity> entities, NetClient netClient) {
        _entities = entities;
        _netClient = netClient;

        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, _) => { _lastId = 0; };
    }

    /// <summary>
    /// Process the game object set in this instance with the parameter set in this instance.
    /// </summary>
    /// <returns>The instance of this class for convenience.</returns>
    public EntityProcessor Process() {
        Process(GameObject);
        return this;
    }

    /// <summary>
    /// Process the given game object to (potentially) become an entity. Check for child objects as well and will
    /// recursively process those.
    /// </summary>
    /// <param name="gameObject">The game object to process.</param>
    /// <param name="entries">Entity registry entries to check against for the entity or null to use all
    /// top-level entries.</param>
    /// <param name="parentClientObject">The client object of the parent entity for this entity or null if no such
    /// parent exists.</param>
    private void Process(
        GameObject gameObject,
        IEnumerable<EntityRegistryEntry> entries = null,
        GameObject parentClientObject = null
    ) {
        EntityRegistryEntry foundEntry;

        // If the given entries are null, query the entity registry for all top-level entries
        // Otherwise only use the given entries (used for child entities)
        if (entries == null) {
            // (coop, 0.7.4) an enemy placed in the room that no entry names gets the general one, by how it is as the room
            // loads, so every game picks alike. One a script makes later does not: the other games can't build it
            // (EntitySpawner.CanSpawn)
            if (!EntityRegistry.TryGetEntry(gameObject, out foundEntry) &&
                !(UseStableSceneId && EntityRegistry.TryGetUnlisted(gameObject, out foundEntry))) {
                return;
            }
        } else {
            if (!EntityRegistry.TryGetEntry(entries, gameObject, out foundEntry)) {
                return;
            }
        }

        ushort id;

        // If a spawned ID is defined we check whether an entity with the given ID already exists
        // Otherwise we find a new ID that isn't used yet
        if (SpawnedId.HasValue && gameObject == GameObject) {
            id = SpawnedId.Value;

            if (_entities.ContainsKey(id)) {
                Logger.Warn(
                    $"Tried registering entity with forced ID ({id}), but an entity with the ID already exists"
                );
                return;
            }
        } else if (UseStableSceneId) {
            id = GetStableSceneId(gameObject, foundEntry.Type);

            if (_entities.TryGetValue(id, out var existingEntity)) {
                if (existingEntity.Object.Host != gameObject) {
                    Logger.Error(
                        $"Stable entity ID collision ({id}) between '{existingEntity.Object.Host.name}' and '{gameObject.name}'"
                    );
                }

                return;
            }
        } else {
            if (_entities.Count >= ushort.MaxValue) {
                Logger.Error("Could not register entity because ID space is full!");
                return;
            }

            // First find a usable ID that is not registered to an entity already
            while (_entities.ContainsKey(_lastId)) {
                _lastId++;
            }

            id = _lastId;
            _lastId++;
        }

        // Get the array of component types for the entity or create an empty one if it is null
        var componentTypes = foundEntry.ComponentTypes ?? [];

        // Depending on whether a parent object was given we create the entity with this parent object
        Entity entity;
        if (parentClientObject == null) {
            Logger.Info($"Registering entity ({foundEntry.Type}) '{gameObject.name}' with ID '{id}'");

            entity = new Entity(
                _netClient,
                id,
                foundEntry.Type,
                gameObject,
                types: componentTypes
            );
        } else {
            Logger.Info(
                $"Registering entity ({foundEntry.Type}) '{gameObject.name}' with ID '{id}' with parent: {parentClientObject.name}"
            );

            // Find the correct child of the client object of the parent entity
            var clientObject = parentClientObject.GetChildren()
                                                 .FirstOrDefault(c => {
                                                         if (Entities.Any(processedEntity =>
                                                                 processedEntity.Object.Client == c
                                                             )) {
                                                             return false;
                                                         }

                                                         return c.name.Contains(foundEntry.BaseObjectName);
                                                     }
                                                 );
            if (clientObject == null) {
                Logger.Warn("Could not find child of client object of parent entity");
                return;
            }

            Logger.Debug(
                $"Found child of client object of parent entity: {clientObject.name}, {clientObject.GetInstanceID()}"
            );

            entity = new Entity(
                _netClient,
                id,
                foundEntry.Type,
                gameObject,
                clientObject,
                componentTypes
            );
        }

        _entities[id] = entity;

        Entities.Add(entity);
        entity.ActiveUnknown = LateLoad && UseStableSceneId;

        // If this entry has child entries, we recursively check the children of the object as well
        if (foundEntry.Children != null) {
            foreach (var childObj in gameObject.GetChildren()) {
                Process(childObj, foundEntry.Children, entity.Object.Client);
            }
        }

        if (LateLoad && IsSceneHostDetermined) {
            if (IsSceneHost) {
                // Since this is a late load it needs to be initialized as host if we are the scene host
                entity.InitializeHost(SceneHostEpoch);
            } else {
                // (coop, 0.5 enemies B) a wave enemy held running learns its scene host, or its original runs on here
                // (coop, 0.7 update) at the room's scene-host epoch (NativeStartup.LateClientEpoch), not 0
                var knows = NativeStartup.LateClientKnowsHost(entity.KeepsStartupRunning, SpawnedId.HasValue);
                var epoch = NativeStartup.LateClientEpoch(SceneHostEpoch);
                if (knows) entity.InitializeClient(epoch);
                if (Component.HealthManagerComponent.LogsHealth) {
                    Logger.Debug($"(coop) late load as scene client: {gameObject.name}, initialized {knows} with " +
                                 $"epoch {(knows ? epoch : 0)}, scene epoch {SceneHostEpoch}");
                }
                // Since this is a late load we need to update the 'active' state of the entity
                entity.UpdateIsActive(true);
            }
        }
    }

    /// <summary>
    /// Creates the same ID for a static scene object even when another client has a different set or discovery order.
    /// </summary>
    private static ushort GetStableSceneId(GameObject gameObject, EntityType type) {
        var key = SceneKeys.Of(gameObject.scene.name); // (coop, 0.7.1) the rooms where two ids would be alike
        var hierarchy = new Stack<Transform>();

        for (var current = gameObject.transform; current != null; current = current.parent) {
            hierarchy.Push(current);
        }

        // (coop, 0.5 enemies B) the First Sinner's pins by their names, not where physics left them (NamedIds)
        if (gameObject.GetComponent<FlockFlyer>() != null && FlockCopies.TracksFlockCopies() || NamedIds.Hashes(type)) {
            return FlockCopies.Id(key, hierarchy.Select(t => (t.name, t.GetSiblingIndex())));
        }

        // (coop) an object a scene object made on Awake is hashed from its maker (PreMadeIds)
        var maker = MakerOf(gameObject);
        return PreMadeIds.Hash(key, PreMadeIds.Chain(Chain(gameObject.transform), maker ? MakerChain(maker) : null));

        static List<(string Name, float X, float Y, float Z)> Chain(Transform leaf) {
            var chain = new List<(string Name, float X, float Y, float Z)>();
            for (var current = leaf; current != null; current = current.parent) {
                var position = current.localPosition;
                chain.Insert(0, (current.name, position.x, position.y,
                    PreMadeIds.KeyZ(position.z, current.GetComponent<SetZRandom>() != null)));
            }

            return chain;
        }

        // the maker by names and sibling places only: its corpse's place differed between the two games when the gnats
        // registered (gnat_ids' first green, 2026-11-14_005543: no two ids alike)
        static List<(string Name, float X, float Y, float Z)> MakerChain(Transform leaf) {
            var chain = new List<(string Name, float X, float Y, float Z)>();
            for (var current = leaf; current != null; current = current.parent) {
                chain.Insert(0, (current.name, current.GetSiblingIndex(), 0f, 0f));
            }

            return chain;
        }
    }

    // (coop) each object made by a PreInstantiateGameObject, by the object that made it; read once a frame and scene
    private static Dictionary<GameObject, Transform> _makers = new();
    private static int _makersFrame = -1;
    private static UnityEngine.SceneManagement.Scene _makersScene;

    /// <summary>(coop) The scene object whose PreInstantiateGameObject made this root object on Awake, or null.</summary>
    private static Transform MakerOf(GameObject gameObject) {
        if (gameObject.transform.parent != null) return null;
        if (_makersFrame != Time.frameCount || _makersScene != gameObject.scene) {
            _makersFrame = Time.frameCount;
            _makersScene = gameObject.scene;
            _makers = new Dictionary<GameObject, Transform>();
            // (coop, 0.5) the room's own makers (a corpse's is under its enemy): a look through every loaded object,
            // hidden ones too, grew each room's registration with the game's GlobalPool (load_scan; SceneScan)
            // shortcut: a maker outside its made object's scene is missed; look through every scene if one ever is
            var makers = SceneScan.SceneOnly() && gameObject.scene.isLoaded
                ? gameObject.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PreInstantiateGameObject>(true))
                : UnityEngine.Object.FindObjectsByType<PreInstantiateGameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var pre in makers) {
                if (pre.InstantiatedGameObject) _makers[pre.InstantiatedGameObject] = pre.transform;
            }
        }

        return _makers.TryGetValue(gameObject, out var maker) ? maker : null;
    }
}
