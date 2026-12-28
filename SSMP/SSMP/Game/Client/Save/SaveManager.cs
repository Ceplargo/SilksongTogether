using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using GlobalEnums;
using MonoMod.RuntimeDetour;
using SSMP.Collection;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Save.Complex;
using SSMP.Game.Settings;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Serialization;
using SSMP.Util;
using TeamCherry.SharedUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using Logger = SSMP.Logging.Logger;
using MapZone = GlobalEnums.MapZone;
using Object = UnityEngine.Object;

// ReSharper disable AssignNullToNotNullAttribute
#pragma warning disable CS8620 // Argument cannot be used for parameter due to differences in the nullability of
// reference types.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
#pragma warning disable CS8604 // Possible null reference argument.
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.

namespace SSMP.Game.Client.Save;

/// <summary>
/// Class that manages save data synchronisation.
/// </summary>
internal class SaveManager {
    /// <summary>
    /// The save data instance that contains mappings for what to sync and their indices.
    /// </summary>
    private static SaveDataMapping SaveDataMapping => SaveDataMapping.Instance;

    /// <summary>
    /// The net client instance to send save updates.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// The entity manager to check whether we are scene host.
    /// </summary>
    private readonly EntityManager _entityManager;

    /// <summary>
    /// The save changes instance to apply immediate in-world changes from received save data.
    /// </summary>
    private readonly SaveChanges _saveChanges;

    /// <summary>
    /// List of data classes for each FSM that has a persistent int/bool or geo rock attached to it.
    /// </summary>
    private readonly List<PersistentFsmData> _persistentFsmData;

    /// <summary>
    /// The current scene's saved objects already looked at (watched or skipped), and that scene: a later look adds
    /// only the ones that came out since.
    /// </summary>
    private readonly HashSet<Object> _seenPersistents = [];

    private Scene _persistentScene;

    private float _nextPersistentLook;

    /// <summary>
    /// Dictionary of BossSequenceDoor.Completion structs in the PlayerData for comparing changes against.
    /// </summary>
    private readonly Dictionary<string?, BossSequenceDoor.Completion> _bsdCompHashes;

    /// <summary>
    /// Dictionary of BossStatue.Completion structs in the PlayerData for comparing changes against.
    /// </summary>
    private readonly Dictionary<string?, BossStatue.Completion> _bsCompHashes;

    /// <summary>
    /// Dictionary of hash codes for list variables in the PlayerData for comparing changes against.
    /// </summary>
    private readonly Dictionary<string?, int> _listHashes;

    /// <summary>
    /// List of FieldInfo for fields in PlayerData that are simple values that should be synced. Used for looping
    /// over to check for changes and network those changes.
    /// </summary>
    private readonly List<FieldInfo> _playerDataSimpleSyncFields;

    /// <summary>
    /// For each of <see cref="_playerDataSimpleSyncFields"/>, a compiled check whether it differs between the current
    /// and the last PlayerData, or null for a field compared by reflection; built at the first connect.
    /// </summary>
    private Func<PlayerData, PlayerData, bool>?[] _playerDataChanged = [];

    /// <summary>
    /// Dictionary of variable names mapped to FieldInfo for fields in PlayerData that are compound values that should
    /// be synced. Used for resetting the instance of PlayerData for last values and checking for updates to compound
    /// values.
    /// </summary>
    private readonly List<FieldInfo> _playerDataCompoundSyncFields;

    /// <summary>
    /// Names of the item containers in PlayerData that should be synced (see <see cref="ComplexFieldSpecs"/>).
    /// </summary>
    private readonly List<string> _complexSyncFields;

    /// <summary>
    /// The last read projection of each synced item container, for finding changes; null until connected.
    /// </summary>
    private Dictionary<string, Projection>? _lastComplex;

    /// <summary>
    /// Seconds between item container polls; reading every container by reflection each frame costs frame time.
    /// </summary>
    private const float ComplexPollInterval = 0.2f;

    /// <summary>
    /// The unscaled time of the last item container poll.
    /// </summary>
    private float _lastComplexPoll;

    /// <summary>
    /// (coop) Whether the update being applied is the server's value for this player's refused change of a one-of-a-kind
    /// action (decision "The lock").
    /// </summary>
    private bool _putBack;

    /// <summary>
    /// Whether the join's snapshot is being applied (0.3.23 K8: its refreshes are a load's).
    /// </summary>
    private bool _joining;

    /// <summary>(0.7.1 sounds A) The join's arrived deaths, kept by one search at its end (SaveSyncRules.WaitsForSnapshotEnd).</summary>
    private readonly HashSet<(string Id, string SceneName)> _arrivedDeaths = [];

    /// <summary>
    /// (0.7.1 sounds A) How many arrived deaths the last join kept by its one search: 0 when it had none, or searched
    /// for each (JoinSearchesOnce skipped). Read by CoopQA (killed_stays_dead's join from inside the room).
    /// </summary>
    internal static int JoinDeathsKept;

    /// <summary>
    /// (coop) The hook that skips the game's own save in a friend's game (<see cref="SaveGameUnlessFriend"/>).
    /// </summary>
    private Hook? _saveGameHook;

    /// <summary>(coop, 0.3.21) The hook that sends this game's semi-persistent resets (<see cref="ResetSemiEverywhere"/>).
    /// </summary>
    private Hook? _resetSemiHook;

    /// <summary>(coop, 0.5 enemies B) The hook that sends the game's FSM writes of a saved bool (<see cref="FsmBoolWrite"/>).
    /// </summary>
    private Hook? _fsmBoolWriteHook;

    /// <summary>(coop, 0.3.21) The game whose room saves send a shared enemy id's death (<see cref="OnRoomSaved"/>).
    /// </summary>
    private global::GameManager? _roomSaves;

    /// <summary>(coop, 0.3.21) The shared enemy ids of a room save (id, enemies, semi) and whether this game was the
    /// room's scene host, read on the next update (<see cref="SendRoomSavedDeaths"/>), or null.</summary>
    private (Dictionary<PersistentItemKey, (int n, bool semi)> ids, bool host)? _roomSaved;

    /// <summary>(coop, 0.3.21) The room's enemy ids two or more enemies share (how many, semi-persistent), noted as
    /// the room is watched: at its leave a killed enemy's own object is gone (the both-killed probe, f8b03dd).</summary>
    private readonly Dictionary<PersistentItemKey, (int n, bool semi)> _roomShared = new();

    /// <summary>(coop, 0.3.21) Another game's reset arrived: this game runs its own once, next update.</summary>
    private bool _semiResetDue;

    /// <summary>(coop, 0.3.21) This game runs a reset another game sent: not sent again.</summary>
    private bool _applyingSemiReset;

    /// <summary>
    /// PlayerData instance that contains the last values of the currently used PlayerData for comparison checking.
    /// </summary>
    private PlayerData? _lastPlayerData;

    /// <summary>
    /// List of HashSet variables in PlayerData.
    /// </summary>
    /// <summary>
    /// (coop, optimization fix B) Each compound variable's field, looked up once: by name every frame it made new
    /// arrays in the game's Mono (OnUpdateCompounds, 262 MB in a 30-minute co-op walk, test PC job 25).
    /// </summary>
    private static readonly Dictionary<string, FieldInfo> CompoundFields = new();

    private static readonly List<string> HashSetVariables = [
        "scenesEncounteredBench",
        "scenesEncounteredCocoon",
        "scenesMapped",
        "scenesVisited"
    ];

    /// <summary>
    /// Whether the player is hosting the server, which means that player specific save data is not networked
    /// to the server.
    /// </summary>
    public bool IsHostingServer { get; set; }

    /// <summary>
    /// The server settings this client received, for whether item sharing is on.
    /// </summary>
    private readonly ServerSettings _serverSettings;

    /// <summary>
    /// The save updates sent in the last minute, for a rejoin after a dropped connection.
    /// </summary>
    private readonly HeldSaveUpdates _held;

    /// <summary>(0.7.1 hits) A friend's loadout: when a change of it goes out, and the kept one the join brought.</summary>
    private readonly LoadoutWatch _loadout = new();
    private byte[]? _keptLoadout;

    /// <summary>(0.7.1 hits) The host's game has everything the server sent it before this number (LoadoutHolds).</summary>
    public static event Action<int>? LoadoutSettled;

    // (coop, 0.4 World A) the server's one order of shared writes, as this game follows it (SaveOrder)
    private readonly SaveOrder _order = new();

    public SaveManager(NetClient netClient, EntityManager entityManager, ServerSettings serverSettings) {
        _netClient = netClient;
        _entityManager = entityManager;
        _serverSettings = serverSettings;
        _saveChanges = new SaveChanges();
        _held = new HeldSaveUpdates();

        _persistentFsmData = [];
        _bsdCompHashes = new Dictionary<string?, BossSequenceDoor.Completion>();
        _bsCompHashes = new Dictionary<string?, BossStatue.Completion>();
        _listHashes = new Dictionary<string?, int>();
        _playerDataSimpleSyncFields = [];
        _playerDataCompoundSyncFields = [];
        _complexSyncFields = [];
    }

    /// <summary>
    /// Initializes the save manager by loading the save data json.
    /// </summary>
    public void Initialize() {
        _netClient.ConnectEvent += OnConnect;

        foreach (var field in typeof(PlayerData).GetFields()) {
            var fieldName = field.Name;

            if (!SaveDataMapping.PlayerDataVarProperties.TryGetValue(fieldName, out var varProps)
                || !varProps.Sync || fieldName == Loadout.FieldName // sent by SendLoadoutChange, not as a field
               ) {
                continue;
            }

            var compoundField = SaveDataMapping.StringListVariables.Contains(fieldName) ||
                                SaveDataMapping.BossSequenceDoorCompletionVariables.Contains(fieldName) ||
                                SaveDataMapping.BossStatueCompletionVariables.Contains(fieldName) ||
                                SaveDataMapping.VectorListVariables.Contains(fieldName) ||
                                SaveDataMapping.IntListVariables.Contains(fieldName) ||
                                HashSetVariables.Contains(fieldName);

            if (ComplexFieldSpecs.All.ContainsKey(fieldName)) {
                _complexSyncFields.Add(fieldName);
            } else if (compoundField) {
                _playerDataCompoundSyncFields.Add(field);
            } else {
                _playerDataSimpleSyncFields.Add(field);
            }
        }
    }

    /// <summary>
    /// Register the relevant hooks for save-related operations.
    /// </summary>
    public void RegisterHooks() {
        SceneManager.activeSceneChanged += OnSceneChanged;

        // (coop) First, so a one-of-a-kind action's marker is closed before the frame's changes are compared
        ClaimHooks.Register();
        FleaCampSeats.Register();
        // (coop, 0.6) the room's scene host rolls each Black Thread World enemy's thread, the others read it
        ThreadedRolls.Register(
            () => _netClient.IsConnected, () => _entityManager.SceneRoleDetermined, () => _entityManager.IsSceneHost,
            (index, value) => SendSaveUpdate(index, value, "")
        );
        MonoBehaviourUtil.Instance.OnUpdateEvent += ThreadedRolls.OnUpdate;
        // (coop, 0.3.22) after ClaimHooks, so its hand-in hook is the outer one: a refused hand-in opens no marker
        DeliveryCarrier.Register();
        try {
            _saveGameHook ??= new Hook(
                typeof(global::GameManager).GetMethod(
                    nameof(global::GameManager.SaveGame), BindingFlags.NonPublic | BindingFlags.Instance, null,
                    [typeof(int), typeof(Action<bool>), typeof(bool), typeof(AutoSaveName)], null
                )!,
                SaveGameUnlessFriend
            );
        } catch (Exception e) {
            Logger.Error($"Could not hook the game's save, a friend's game saves into its own folder as before:\n{e}");
        }
        try {
            _resetSemiHook ??= new Hook(
                typeof(global::GameManager).GetMethod(nameof(global::GameManager.ResetSemiPersistentItems))!,
                ResetSemiEverywhere
            );
        } catch (Exception e) {
            Logger.Error($"Could not hook the game's semi-persistent reset, a death or bench resets this game only:\n{e}");
        }
        try {
            _fsmBoolWriteHook ??= new Hook(
                typeof(HutongGames.PlayMaker.Actions.SetPersistentBoolSaveData).GetMethod(
                    nameof(HutongGames.PlayMaker.Actions.SetPersistentBoolSaveData.OnEnter)
                )!,
                FsmBoolWrite
            );
        } catch (Exception e) {
            Logger.Error($"Could not hook the game's FSM writes of saved bools, a story clear-out stays in its game:\n{e}");
        }
        MonoBehaviourUtil.Instance.OnUpdateEvent += ClaimHooks.OnUpdate;
        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdatePlayerData;
        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdatePersistents;
        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdateCompounds;
        MonoBehaviourUtil.Instance.OnUpdateEvent += OnUpdateComplex;
        MonoBehaviourUtil.Instance.OnUpdateEvent += _saveChanges.OnUpdate;
    }

    /// <summary>
    /// Deregister the relevant hooks for save-related operations.
    /// </summary>
    public void DeregisterHooks() {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        _loadout.Left();

        MonoBehaviourUtil.Instance.OnUpdateEvent -= ClaimHooks.OnUpdate;
        ClaimHooks.Deregister();
        FleaCampSeats.Deregister();
        MonoBehaviourUtil.Instance.OnUpdateEvent -= ThreadedRolls.OnUpdate;
        ThreadedRolls.Deregister();
        DeliveryCarrier.Deregister();
        _saveGameHook?.Dispose();
        _saveGameHook = null;
        _resetSemiHook?.Dispose();
        _resetSemiHook = null;
        _fsmBoolWriteHook?.Dispose();
        _fsmBoolWriteHook = null;
        if (_roomSaves != null) _roomSaves.SavePersistentObjects -= OnRoomSaved;
        _roomSaves = null;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdatePlayerData;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdatePersistents;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdateCompounds;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= OnUpdateComplex;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= _saveChanges.OnUpdate;
    }

    /// <summary>
    /// Callback method for when the player connects to a server, so we can reset the player data.
    /// </summary>
    /// <param name="serverInfo">The server info received from the server.</param>
    private void OnConnect(ServerInfo serverInfo) {
        // The server took the held save updates with the join (or they were another run's)
        _held.Connected(serverInfo.RunId);
        _order.Clear();

        if (serverInfo.FullSynchronisation) {
            ResetLastPlayerData();
        }
    }

    /// <summary>
    /// Resets the PlayerData instance that stores the last values of all synchronised fields.
    /// </summary>
    private void ResetLastPlayerData() {
        var pd = PlayerData.instance;

        _lastPlayerData = new PlayerData();
        if (SaveSyncRules.CompilesChecks(_playerDataChanged.Length, _playerDataSimpleSyncFields.Count)) {
            _playerDataChanged = _playerDataSimpleSyncFields.Select(ChangedCheck).ToArray();
        }

        foreach (var field in _playerDataSimpleSyncFields) {
            var value = field.GetValue(pd);
            field.SetValue(_lastPlayerData, value);
        }

        foreach (var field in _playerDataCompoundSyncFields) {
            var value = field.GetValue(pd);
            field.SetValue(_lastPlayerData, GetCompoundCopy(value));
        }

        _lastComplex = _complexSyncFields.ToDictionary(name => name, ComplexFieldReader.Read);
    }

    /// <summary>
    /// A compiled check whether a PlayerData field differs between two instances, with the same Equals as before.
    /// Comparing the 1300 synced fields every frame by reflection (two boxed reads and a closure each) made about
    /// 95 MB of garbage a second, and the game's collector then raised its heap limit by 10% again and again (the
    /// game grew to 8.8 GB in an hour).
    /// </summary>
    /// <param name="field">The field.</param>
    /// <returns>The check, or null if it cannot be compiled (that field is then compared by reflection).</returns>
    private static Func<PlayerData, PlayerData, bool>? ChangedCheck(FieldInfo field) {
        try {
            var current = Expression.Parameter(typeof(PlayerData), "current");
            var last = Expression.Parameter(typeof(PlayerData), "last");
            Expression a = Expression.Field(current, field), b = Expression.Field(last, field);
            var type = field.FieldType;
            var typedEquals = type.GetMethod(nameof(Equals), [type]);
            Expression equal = !type.IsValueType
                ? Expression.Call(typeof(object).GetMethod(nameof(Equals), [typeof(object), typeof(object)])!, a, b)
                : typedEquals != null && typedEquals.GetParameters()[0].ParameterType == type
                    // float's own Equals, as the boxed one: NaN equals NaN
                    ? Expression.Call(a, typedEquals, b)
                    : Expression.Equal(a, b);
            return Expression.Lambda<Func<PlayerData, PlayerData, bool>>(Expression.Not(equal), current, last).Compile();
        } catch (Exception e) {
            Logger.Warn($"Comparing PlayerData.{field.Name} by reflection, no compiled check: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// Update hook that sends the changes in the synced item containers, a few times per second.
    /// </summary>
    private void OnUpdateComplex() {
        if (_lastComplex == null || Time.unscaledTime - _lastComplexPoll < ComplexPollInterval) {
            return;
        }

        var gm = global::GameManager.instance;
        if (!gm || gm.GameState == GameState.MAIN_MENU) {
            return;
        }

        _lastComplexPoll = Time.unscaledTime;
        // (0.7.1 hits) in one update: a spent Memory Locket and the slot it opened arrive both or neither
        _netClient.UpdateManager.InOneUpdate(() => {
            foreach (var name in _complexSyncFields) {
                SendComplexChanges(name);
            }

            SendLoadoutChange();
        });
    }

    /// <summary>
    /// (0.7.1 hits, NOTES 3144) A friend's changed loadout, whole. The host's is in its own save (never Joined).
    /// </summary>
    private void SendLoadoutChange() {
        if (_netClient.IsConnected && Loadout.Keeps() && _loadout.Change(PlayerData.instance, Loadout.Read) is { } worn) {
            CheckSendSaveUpdate(Loadout.FieldName, () => EncodeSaveDataValue(Loadout.FieldName, worn));
        }
    }

    /// <summary>
    /// Send the changes in the item container since it was last read, as a change list.
    /// </summary>
    /// <param name="name">The name of the container field.</param>
    private void SendComplexChanges(string name) {
        if (_lastComplex == null || !_lastComplex.TryGetValue(name, out var last)) {
            return;
        }

        // (coop, optimization) nothing changed since the last read: no new projection and no compare, which made about
        // 2 MB of garbage a second per game with full lists (test PC job 102); a change takes the full read below
        if (ComplexFieldReader.SkipsUnchanged() && ComplexFieldReader.Unchanged(name, last)) {
            return;
        }

        var spec = ComplexFieldSpecs.All[name];
        var current = ComplexFieldReader.Read(name);
        _lastComplex[name] = current;

        var changes = ProjectionOps.Diff(last, current, spec);
        if (changes.Count == 0) {
            return;
        }

        Logger.Debug($"Item container ({name}) changed: {changes.Count} changes");
        // The containers are Additive in save-data.json: shared ones travel as changes, per-player ones as new
        // values, because the server's copy of a player's container may start empty
        CheckSendSaveUpdate(
            name,
            () => EncodeSaveDataValue(name, ProjectionOps.Encode(true, ProjectionOps.Diff(last, current, spec, absolute: true))),
            () => EncodeSaveDataValue(name, ProjectionOps.Encode(false, changes))
        );
    }

    /// <summary>
    /// Apply an item container update from the server. Our own unsent changes go out first, so the update does not
    /// hide them, and the result is taken as known, so it is not sent back.
    /// </summary>
    /// <param name="name">The name of the container field.</param>
    /// <param name="data">The update: changes, or new values when its snapshot flag is set.</param>
    private void ApplyComplexUpdate(string name, byte[] data) {
        // An empty value is a container the server never stored
        if (data.Length == 0) {
            return;
        }

        var (snapshot, changes) = ProjectionOps.Decode(data);
        _netClient.UpdateManager.InOneUpdate(() => {
            SendComplexChanges(name);
            if (name == Server.Save.ServerSaveData.Collectables) SendLoadoutChange(); // the slot a spent locket opened goes along
        });
        ComplexFieldApplier.Apply(name, snapshot, changes);
        if (_lastComplex != null) {
            _lastComplex[name] = ComplexFieldReader.Read(name);
        }
    }

    /// <summary>
    /// Update hook to check for changes in the PlayerData instance.
    /// </summary>
    private void OnUpdatePlayerData() {
        var pd = PlayerData.instance;
        if (_lastPlayerData == null) {
            return;
        }

        var gm = global::GameManager.instance;
        if (!gm) {
            return;
        }

        if (gm.GameState == GameState.MAIN_MENU) {
            return;
        }

        for (var i = 0; i < _playerDataSimpleSyncFields.Count; i++) {
            if (_playerDataChanged[i] is { } changed && !changed(pd, _lastPlayerData)) {
                continue;
            }

            // In its own method: the closures it sends with would otherwise be allocated for every field, every frame
            SendPlayerDataChange(pd, _lastPlayerData, _playerDataSimpleSyncFields[i]);
        }
    }

    /// <summary>
    /// Send a PlayerData field's change, if it changed since the last read.
    /// </summary>
    /// <param name="pd">The current PlayerData.</param>
    /// <param name="lastPlayerData">The PlayerData with the last values.</param>
    /// <param name="field">The field.</param>
    private void SendPlayerDataChange(PlayerData pd, PlayerData lastPlayerData, FieldInfo field) {
        var currentValue = field.GetValue(pd);
        var lastValue = field.GetValue(lastPlayerData);

        if (Equals(currentValue, lastValue) || Loadout.StaysHome(field.Name, pd.IsCurrentCrestTemp)) {
            return;
        }

        Logger.Debug($"PlayerData value changed from: {lastValue} to {currentValue}");

        field.SetValue(lastPlayerData, currentValue);

        if (field.FieldType == typeof(int)) {
            CheckSendSaveUpdate(
                field.Name,
                () => EncodeSaveDataValue(field.Name, currentValue),
                () => {
                    var delta = (int) currentValue - (int) lastValue;
                    return EncodeSaveDataValue(field.Name, delta);
                }
            );
        } else {
            CheckSendSaveUpdate(field.Name, () => EncodeSaveDataValue(field.Name, currentValue));
        }
    }

    // (coop, 0.4 World A) the room the saved objects were last found in, to tell a reload of the same room
    private string? _persistentRoom;

    /// <summary>
    /// (coop, 0.4 World A) After a reload of the same room, the bools found again whose loaded value differs from the one
    /// this game had before it: each sent as its change (ReloadResend), so every game and the server end with it.
    /// </summary>
    private void SendReloaded(IReadOnlyDictionary<PersistentItemKey, bool> before) {
        var found = _persistentFsmData.Where(d => d is { IsInt: false }).Select(d => d!).ToList();
        var changed = ReloadResend.Changed(before, found.Select(d => (d.PersistentItemKey, d.LastBoolValue, d.Semi)));
        foreach (var data in found.Where(d => changed.Contains(d.PersistentItemKey))) {
            Logger.Info($"Reloaded room changed {data.PersistentItemKey} to {data.LastBoolValue}: sent");
            SendBoolChange(data, data.LastBoolValue);
        }
    }

    /// <summary>
    /// Callback method for when the scene changes. Used to check for GeoRock, PersistentInt and PersistentBool
    /// instances in the scene.
    /// </summary>
    /// <param name="oldScene">The old scene.</param>
    /// <param name="newScene">The new scene.</param>
    private void OnSceneChanged(Scene oldScene, Scene newScene) {
        // (coop, 0.4 World A) a reload of the same room: the bools as this game had them, to send those it changed
        var reload = newScene.name == _persistentRoom
            ? _persistentFsmData.Where(d => d is { IsInt: false } && !IsDestroyed(d))
                .GroupBy(d => d!.PersistentItemKey).ToDictionary(g => g.Key, g => g.First()!.LastBoolValue)
            : null;
        _persistentFsmData.Clear();
        _seenPersistents.Clear();
        _roomShared.Clear();
        _persistentScene = newScene;
        _persistentRoom = newScene.name;
        WatchPersistents(newScene);
        if (reload != null && ReloadResend.Resends()) SendReloaded(reload);

        // (coop, 0.3.21) joined again after the room's items (their Awake joined it as the room loaded), so its turn
        // comes after theirs; shortcut: an enemy brought out later saves after it, fine while shared ids are out at load
        if (_roomSaves != null) _roomSaves.SavePersistentObjects -= OnRoomSaved;
        _roomSaves = global::GameManager.instance;
        if (_roomSaves != null) _roomSaves.SavePersistentObjects += OnRoomSaved;
    }

    // (coop, fix L) WatchPersistents' reused lists: the room's roots, and per component type the look's finds and one
    // root's (one look at a time, on the main thread; test PC job 96)
    private readonly List<GameObject> _roots = [];
    private readonly List<GameObject> _partRoots = [];

    private static class Found<T> where T : Component {
        public static readonly List<T> All = [];
        public static readonly List<T> OfRoot = [];
    }

    /// <summary>
    /// Watch the GeoRock, PersistentInt and PersistentBool instances out in the scene that were not looked at yet.
    /// </summary>
    /// <param name="newScene">The scene.</param>
    private void WatchPersistents(Scene newScene) {
        // (coop, fix L) the room's own active objects, as FindObjectsByType gives them and the scene test below keeps;
        // GetComponentsInChildren(false) also gave objects not out yet (Bone_04's spawned Pilgrims, test PC job 81b).
        // Into reused lists: an array for each root and type through LINQ made 106 to 114 KB a look, twice a second
        // (the old look 9 to 23 KB; test PC job 96)
        var sceneOnly = SceneScan.SavesSceneOnly();
        _roots.Clear();
        if (sceneOnly && newScene.isLoaded) newScene.GetRootGameObjects(_roots);
        // (coop, 0.6 world A) and the scenes loaded beside the room as its parts (SaveScenes: Aqueduct_05_caravan)
        var gm = global::GameManager.SilentInstance;
        var moveTarget = gm != null && gm.IsInSceneTransition ? gm.nextSceneName : null;
        bool InRoom(Scene scene) => scene == newScene ||
                                    (scene.isLoaded && SaveScenes.Watched(scene.name, newScene.name, moveTarget));
        if (sceneOnly && newScene.isLoaded) {
            for (var i = 0; i < SceneManager.sceneCount; i++) {
                var part = SceneManager.GetSceneAt(i);
                if (part == newScene || !InRoom(part)) continue;
                part.GetRootGameObjects(_partRoots);
                _roots.AddRange(_partRoots);
            }
        }
        List<T> Out<T>() where T : Component {
            var all = Found<T>.All;
            all.Clear();
            if (!sceneOnly) {
                all.AddRange(Object.FindObjectsByType<T>(FindObjectsSortMode.None));
                return all;
            }

            foreach (var root in _roots) {
                Found<T>.OfRoot.Clear();
                root.GetComponentsInChildren(false, Found<T>.OfRoot);
                foreach (var component in Found<T>.OfRoot) {
                    if (component.gameObject.activeInHierarchy) all.Add(component);
                }
            }

            return all;
        }
        // (coop, fix M) the game's levers and saved objects, scanned once for every object this look finds (one frame)
        var once = SceneScan.OneScanPerLook();
        Lever_tk2d[]? levers = null;
        Lever[]? plainLevers = null;
        PersistentBoolItem[]? allItems = null;

        foreach (var geoRock in Out<GeoRock>()) {
            var geoRockObject = geoRock.gameObject;

            if (!InRoom(geoRockObject.scene) || !_seenPersistents.Add(geoRock)) {
                continue;
            }

            var persistentItemData = new PersistentItemKey {
                Id = geoRockObject.name,
                SceneName = global::GameManager.GetBaseSceneName(geoRockObject.scene.name)
            };

            Logger.Info($"Found Geo Rock in scene: {persistentItemData}");

            var fsm = geoRock.GetComponent<PlayMakerFSM>();
            if (!fsm) {
                Logger.Info("  Could not find FSM belonging to Geo Rock object, skipping");
                continue;
            }

            var fsmInt = fsm.FsmVariables.GetFsmInt("Hits");

            PersistentFsmData persistentFsmData = null!;
            persistentFsmData = new PersistentFsmData {
                PersistentItemKey = persistentItemData,
                Owner = geoRock,
                GetCurrentInt = () => fsmInt.Value,
                // (coop, 0.3.21) the hits this game's rock missed are played as the game's BreakFromBreaker does, sent as
                // TAKE DAMAGE (only Hits set to 0, it stayed in Idle); the rock ends at the arrived count all the same
                SetCurrentInt = value => {
                    var owed = GeoRockHold.Owed(fsmInt.Value, value);
                    fsmInt.Value = value + owed;
                    persistentFsmData.Held.Paid(owed);
                    for (; owed > 0; owed--) fsm.SendEvent("TAKE DAMAGE");
                    fsmInt.Value = value;
                },
                // (coop, 0.7 looks) a hit made before this player was in the room: the rock as its save would load it
                SetIntUnpaid = value => {
                    if (value >= fsmInt.Value) return;
                    fsmInt.Value = value;
                    if (value == 0 && fsm.ActiveStateName is ("Idle" or "Gleam")) fsm.SetState("Broken");
                },
                LastIntValue = fsmInt.Value
            };

            _persistentFsmData.Add(persistentFsmData);
            GeoRockHold.Rocks.Remove(geoRock);
            GeoRockHold.Rocks.Add(geoRock, persistentFsmData.Held);
        }

        foreach (var persistentBoolItem in Out<PersistentBoolItem>()) {
            var itemObject = persistentBoolItem.gameObject;

            if (!InRoom(itemObject.scene) || !_seenPersistents.Add(persistentBoolItem)) {
                continue;
            }

            // The id and scene the game saves the object under
            var persistentItemData = new PersistentItemKey {
                Id = persistentBoolItem.ItemData.ID,
                SceneName = persistentBoolItem.ItemData.SceneName
            };

            Logger.Info($"Found persistent bool in scene: {persistentItemData}");

            Func<bool>? getCurrentBoolFunc = null;
            Action<bool>? setCurrentBoolAction = null;

            var fsm = FSMUtility.FindFSMWithPersistentBool(itemObject.GetComponents<PlayMakerFSM>());
            System.Action? breakTick = null;
            if (fsm) {
                var fsmBool = fsm.FsmVariables.GetFsmBool("Activated");
                getCurrentBoolFunc = () => fsmBool.Value;
                // (coop, 0.3.21) a break from another game breaks the live object its own way (ArrivedBreaks), when
                // its state takes it now
                bool SendBreak(bool value, bool before, bool held = false) {
                    var state = fsm.Fsm?.ActiveState;
                    var arrived = state == null ? null : ArrivedBreaks.Of(fsm.gameObject.name, fsm.FsmName, value, before,
                        state.Transitions.Select(t => t.EventName).ToList(), SameKey(), held);
                    if (arrived is not { } how) return false;
                    Logger.Info($"Arrived break sent to {fsm.gameObject.name}'s {fsm.FsmName} in {state!.Name}: {how.Event ?? how.State}");
                    if (how.Hits is { } hits) fsm.FsmVariables.GetFsmInt("Hits").Value = hits;
                    if (how.Event != null) fsm.SendEvent(how.Event);
                    else fsm.SetState(how.State);
                    return true;
                }

                // (coop, 0.4) how many live bools here save under its id (Under_27's two Twig Wall (1)s share one); (0.7.3) not
                // those that only read it: Bay_Island_Twins' Masked Squid Control reads its Breakable Wall's, which then
                // never broke in the other game
                int SameKey() => _persistentFsmData.Count(d => d is { IsInt: false, ReadsOnly: false } && d.PersistentItemKey.Equals(persistentItemData));

                // (coop, 0.4) one that arrives mid-hit is tried each frame till its state takes it, RetryS at most
                // (Belltown_basement_03's One Way Wall (4) under lag 50 stayed standing in the host's game)
                // (coop, 0.7.1) a breakable or one-way wall's waits first for the copy of the last swing (ArrivedBreaks.HoldS)
                float retryUntil = 0f, heldUntil = 0f;
                var held = false;
                setCurrentBoolAction = value => {
                    var before = fsmBool.Value;
                    fsmBool.Value = value;
                    var waits = ArrivedBreaks.Waits(value, before, SameKey());
                    var hold = waits ? ArrivedBreaks.HoldS(fsm.gameObject.name, fsm.FsmName, !_joining && EnteredRoom()) : 0f;
                    held = hold > 0f;
                    heldUntil = Time.unscaledTime + hold;
                    if (hold > 0f) Logger.Info($"Arrived break held {hold} s for {fsm.gameObject.name}'s own last hit, in {fsm.ActiveStateName}");
                    retryUntil = waits && (hold > 0f || !SendBreak(value, before)) ? heldUntil + ArrivedBreaks.RetryS : 0f;
                };
                breakTick = () => {
                    if (retryUntil == 0f || Time.unscaledTime < heldUntil) return;
                    if (!fsm || Time.unscaledTime > retryUntil || SendBreak(true, false, held)) retryUntil = 0f;
                };
            }

            var vinePlatform = itemObject.GetComponent<VinePlatform>();
            if (vinePlatform) {
                getCurrentBoolFunc = () => vinePlatform.activated;
                setCurrentBoolAction = value => vinePlatform.activated = value;
            }

            var breakable = itemObject.GetComponent<Breakable>();
            if (breakable) {
                getCurrentBoolFunc = () => breakable.isBroken;
                // (coop, 0.4) a live wall broken in another game breaks here with the game's own break (its solid
                // goes); the flag alone left it standing (PersistentApply.ForBreakable)
                setCurrentBoolAction = value => {
                    if (PersistentApply.ForBreakable(value, breakable.IsBroken, breakable.isActiveAndEnabled)) {
                        Logger.Info($"Arrived break: {itemObject.name} breaks here");
                        breakable.BreakSelf();
                    } else {
                        breakable.isBroken = value;
                    }
                };
            }

            // (0.6 world A) a silk pod another game broke: its own break here if it is out (no silk or shake: those were
            // that player's), and marked broken, which its save reads; the load alone hid it unmarked, so leaving the
            // room saved it whole (PersistentApply.ForSilkPod)
            var silkPod = itemObject.GetComponent<SilkcatcherPlant>();
            if (silkPod) {
                getCurrentBoolFunc = persistentBoolItem.GetCurrentValue;
                setCurrentBoolAction = value => {
                    if (!PersistentApply.ForSilkPod(value, (bool) SilkPodDestroyed.GetValue(silkPod))) {
                        if (LoadsArrivedObjects()) persistentBoolItem.PreSetup();
                        return;
                    }
                    Logger.Info($"Arrived break: {itemObject.name} breaks here");
                    if (silkPod.isActiveAndEnabled) SilkPodBreak.Invoke(silkPod, [false, true]);
                    else persistentBoolItem.PreSetup();
                    SilkPodDestroyed.SetValue(silkPod, true);
                };
            }

            var dreamPlant = itemObject.GetComponent<DreamPlant>();
            if (dreamPlant) {
                getCurrentBoolFunc = () => dreamPlant.completed;
                setCurrentBoolAction = value => dreamPlant.completed = value;
            }

            var dreamPlantOrb = itemObject.GetComponent<DreamPlantOrb>();
            if (dreamPlantOrb) {
                getCurrentBoolFunc = () => dreamPlantOrb.pickedUp;
                setCurrentBoolAction = value => dreamPlantOrb.pickedUp = value;
            }

            // A lever another player turned on plays its own hit here (its sound, then its gates' opening sequence);
            // loading the value jumped its gates open with none (0.3.21, Bone_01's Great Bone Gate)
            var lever = itemObject.GetComponent<Lever_tk2d>();
            if (lever) {
                getCurrentBoolFunc = persistentBoolItem.GetCurrentValue;
                setCurrentBoolAction = value => {
                    var action = lever.isActiveAndEnabled
                        ? PersistentApply.ForLever(value, LeverHit.IsActivated(lever))
                        : LeverArrival.Load;
                    if (action == LeverArrival.Hit) {
                        LeverHit.Play(lever);
                    } else if (action == LeverArrival.Load) {
                        persistentBoolItem.PreSetup();
                    }
                };
            }

            // (0.3.21 Task 8) the other lever class the same: its own hit, once (Bone_08's lever). (0.7 sounds A, E7) And
            // a child lever that saves this item's value (Greymoor_06's drop platform): the arrived value's DROP dropped
            // it at once, about 1 s before the doer's, whose lever waits its delay before it sends the DROP
            var ownPlainLever = itemObject.GetComponent<Lever>();
            var childLever = ownPlainLever ? null : LeverHit.ChildSaving(persistentBoolItem);
            var plainLever = ownPlainLever ? ownPlainLever : childLever;
            if (PersistentApply.PlaysItsLever(ownPlainLever, childLever) && plainLever) {
                getCurrentBoolFunc = persistentBoolItem.GetCurrentValue;
                setCurrentBoolAction = value => {
                    var action = !plainLever.isActiveAndEnabled ? LeverArrival.Load
                        : childLever ? PersistentApply.ForChildLever(value, LeverHit.IsActivated(plainLever), _joining)
                        : PersistentApply.ForLever(value, LeverHit.IsActivated(plainLever));
                    if (action == LeverArrival.Hit) {
                        LeverHit.Play(plainLever);
                    } else if (action == LeverArrival.Load) {
                        persistentBoolItem.PreSetup();
                    }
                };
            }

            // (0.7 sounds A) a pressure plate another player pressed plays its own press here (its plate down, then its
            // gates' Gate.Open, animation and sound); the load snapped Shellwood_02's gate open (PersistentApply.PressesPlate)
            var pressurePlate = itemObject.GetComponent<PersistentPressurePlate>();
            if (pressurePlate) {
                getCurrentBoolFunc = persistentBoolItem.GetCurrentValue;
                setCurrentBoolAction = value => {
                    if (!PersistentApply.PressesPlate(value, PlateActivated(pressurePlate), pressurePlate.isActiveAndEnabled)) {
                        if (!value || !PlateActivated(pressurePlate)) persistentBoolItem.PreSetup();
                        return;
                    }
                    Logger.Info($"Arrived press: {itemObject.name} presses here");
                    PlateDepressed.Invoke(pressurePlate, null);
                    PlateActivate.Invoke(pressurePlate, null);
                };
            }

            // (coop, 0.6 enemies A) a lantern's copy (its FSM off) takes an arrived break with its lamp's own break
            var lamp = SSMP.Game.Client.Entity.Component.LanternBreaks.BreaksCopy(itemObject.name)
                ? itemObject.GetComponentInChildren<Breakable>()
                : null;
            if (lamp) {
                getCurrentBoolFunc = persistentBoolItem.GetCurrentValue;
                setCurrentBoolAction = value => {
                    if (!PersistentApply.ForBreakable(value, lamp.IsBroken, lamp.isActiveAndEnabled)) return;
                    Logger.Info($"Arrived break: {itemObject.name}'s lamp breaks here");
                    lamp.BreakSelf();
                };
            }

            // Any other saved object (pickups, levers, ...): read it as the game does, and apply an arriving value
            // through the game's own loading, from the value stored in SceneData
            if (getCurrentBoolFunc == null || setCurrentBoolAction == null) {
                getCurrentBoolFunc = persistentBoolItem.GetCurrentValue;
                // (coop, 0.4.1) one whose FSM has no "Activated" (Greymoor_06's drop platform) takes an arrived break
                // its own way (ArrivedBreaks), its value kept for its save; else the load, which hid the platform
                var own = itemObject.GetComponents<PlayMakerFSM>();
                setCurrentBoolAction = value => {
                    var before = persistentBoolItem.GetCurrentValue();
                    foreach (var f in own) {
                        var state = f ? f.Fsm?.ActiveState : null;
                        if (state == null || !f.isActiveAndEnabled) continue;
                        if (ArrivedBreaks.Of(itemObject.name, f.FsmName, value, before,
                                state.Transitions.Select(t => t.EventName).ToList()) is not { } how) continue;
                        Logger.Info($"Arrived break sent to {itemObject.name}'s {f.FsmName} in {state.Name}: {how.Event ?? how.State}");
                        persistentBoolItem.SetValueOverride(true);
                        if (how.Event != null) f.SendEvent(how.Event);
                        else f.SetState(how.State);
                        return;
                    }

                    if (LoadsArrivedObjects()) persistentBoolItem.PreSetup();
                };
            }

            // (coop, 0.7.1 looks) a Health Cocoon another game broke, its value here before the copy of that player's swing:
            // its own hit here, which flings its Winged Lifeseeds. The load hid it with none, so this player got no blue
            // health from them (cocoon_arrives). The swing then finds it broken and does nothing
            var healthCocoon = itemObject.GetComponent<HealthCocoon>();
            if (healthCocoon) {
                var load = setCurrentBoolAction;
                setCurrentBoolAction = value => {
                    if (!PersistentApply.ForBreakable(value, persistentBoolItem.GetCurrentValue(), healthCocoon.isActiveAndEnabled)) {
                        load(value);
                        return;
                    }
                    Logger.Info($"Arrived break: {itemObject.name} breaks here");
                    RemoteShakes.Begin();
                    try {
                        // shortcut: struck rightward whatever the hitter's side, so its cap falls right; the swing's own
                        // side when that shows
                        healthCocoon.Hit(new HitInstance {
                            Source = itemObject, AttackType = AttackTypes.Nail, DamageDealt = 1, Multiplier = 1f
                        });
                    } finally {
                        RemoteShakes.End();
                    }
                };
            }

            // (coop, 0.3.21) an enemy another game killed: its copy here never runs its own Die (HealthManager.isDead
            // stays false), so leaving the room saved it alive over the arrived death (Bone_04's Rock Roller); the
            // arrived death overrides the item's value, which its save then keeps (a semi-persistent reset still
            // sets it back)
            if (itemObject.GetComponent<HealthManager>()) {
                var load = setCurrentBoolAction;
                setCurrentBoolAction = value => {
                    load(value);
                    if (value && KeepsArrivedDeaths()) persistentBoolItem.SetValueOverride(true);
                };
            }

            // A gate its own lever here is opening keeps its sequence: the other game's value, sent as that game's
            // sequence started, loaded it open mid-way (0.3.21, Bone_04's Bone Gate)
            var openingLever = LeverHit.LeverOf(itemObject, once ? levers ??= Object.FindObjectsByType<Lever_tk2d>(FindObjectsSortMode.None) : null);
            var openingPlain = LeverHit.PlainLeverOf(itemObject, once ? plainLevers ??= Object.FindObjectsByType<Lever>(FindObjectsSortMode.None) : null);
            if (openingLever || openingPlain) {
                var load = setCurrentBoolAction;
                setCurrentBoolAction = value => {
                    var leverOn = openingLever
                        ? LeverHit.IsActivated(openingLever!)
                        : openingPlain && LeverHit.IsActivated(openingPlain!);
                    if (!PersistentApply.LeftToItsLever(value, leverOn)) {
                        load(value);
                    }
                };
            }

            // A wave arena running or ending here keeps its own end: the other game's win, loaded, completed it at
            // once with a quick gate open (0.3.21, Bone_18's arena)
            var battle = itemObject.GetComponent<BattleScene>();
            System.Action? arenaTick = null;
            if (battle) {
                var loadWin = setCurrentBoolAction;
                var held = new ArenaWinHold();
                setCurrentBoolAction = value => {
                    if (!PersistentApply.LeftToItsArena(value, battle && ArenaState.Started(battle), battle && ArenaState.Done(battle))) {
                        loadWin(value);
                    } else if (value && ArenaWinHold.Loads()) {
                        held.Left(Time.unscaledTime);
                        Logger.Info($"Arena {persistentItemData} left to its own end: started {ArenaState.Started(battle)}, completed {ArenaState.Done(battle)}");
                    }
                };
                // with the room's win message missing, a left win is loaded after all (arena_after, 0.3.21)
                arenaTick = () => {
                    if (battle && held.Due(Time.unscaledTime, ArenaState.Done(battle))) {
                        // the win's stored value may have gone back to this game's own since it came (a run's held load
                        // read it false and left the arena running): stored again before the game's own load reads it
                        var bools = SceneData.instance.PersistentBools;
                        var stored = bools.TryGetValue(persistentItemData.SceneName, persistentItemData.Id, out var saved) && saved.Value;
                        Logger.Info($"Arena {persistentItemData} not ending {ArenaWinHold.GraceS} s after the other game's win: loaded (started {ArenaState.Started(battle)}, its stored win {stored})");
                        if (ArenaWinHold.StoresAgain()) {
                            if (saved != null) {
                                Apart(saved, bools.SetValue).Value = true;
                            } else {
                                bools.SetValue(new PersistentItemData<bool> { ID = persistentItemData.Id, SceneName = persistentItemData.SceneName, Value = true });
                            }
                        }
                        loadWin(true);
                        Logger.Info($"Arena {persistentItemData} after the load: started {ArenaState.Started(battle)}, completed {ArenaState.Done(battle)}");
                    }
                };
            }

            var persistentFsmData = new PersistentFsmData {
                PersistentItemKey = persistentItemData,
                Owner = persistentBoolItem,
                Semi = persistentBoolItem.GetIsSemiPersistent(),
                ReadsOnly = persistentBoolItem.dontSave,
                Enemies = itemObject.GetComponent<HealthManager>()
                    ? EnemiesWithId(persistentItemData.Id, persistentItemData.SceneName, once
                        ? allItems ??= Object.FindObjectsByType<PersistentBoolItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        : null)
                    : 0,
                GetCurrentBool = getCurrentBoolFunc,
                SetCurrentBool = setCurrentBoolAction,
                Tick = arenaTick + breakTick,
                LastBoolValue = SceneData.instance.PersistentBools.TryGetValue(
                    persistentItemData.SceneName,
                    persistentItemData.Id,
                    out var saved
                )
                    // The game is about to load this value into the object; that is not a change to send
                    ? saved.Value
                    : getCurrentBoolFunc.Invoke()
            };

            _persistentFsmData.Add(persistentFsmData);
            if (persistentFsmData.Enemies > 1) {
                _roomShared[persistentItemData] = (persistentFsmData.Enemies, persistentFsmData.Semi);
            }
        }

        foreach (var persistentIntItem in Out<PersistentIntItem>()) {
            var itemObject = persistentIntItem.gameObject;

            if (!InRoom(itemObject.scene) || !_seenPersistents.Add(persistentIntItem)) {
                continue;
            }

            var persistentItemData = new PersistentItemKey {
                Id = persistentIntItem.ItemData.ID,
                SceneName = persistentIntItem.ItemData.SceneName
            };

            Logger.Info($"Found persistent int in scene: {persistentItemData}");

            // Read it as the game does, and apply an arriving value through the game's own loading; (0.3.21) a live
            // StateChangeSequence behind it plays its states as the doer's game did (PersistentApply.ForSequence)
            var sequence = itemObject.GetComponent<StateChangeSequence>();
            var holder = itemObject.GetComponent<BreakableHolder>();
            var cache = RosaryHits.CacheOf(persistentIntItem);
            var persistentFsmData = new PersistentFsmData {
                PersistentItemKey = persistentItemData,
                Owner = persistentIntItem,
                Semi = persistentIntItem.GetIsSemiPersistent(),
                GetCurrentInt = persistentIntItem.GetCurrentValue,
                SetCurrentInt = value => {
                    // (0.3.21) a live BreakableHolder with more hits left plays the doer's hits (PersistentApply.ForHolder)
                    if (holder && PersistentApply.ForHolder(value, HolderHits.Left(holder), holder.isActiveAndEnabled)) {
                        HolderHits.Play(holder, value);
                        return;
                    }

                    // (0.3.21) a live RosaryCache with fewer hits is owed the doer's (PersistentApply.ForCache)
                    if (cache && PersistentApply.ForCache(value, RosaryHits.State(cache!), cache!.isActiveAndEnabled)) {
                        RosaryHits.Owe(cache!, value);
                        return;
                    }

                    // (0.7.3) a live one that already took those hits loads nothing (a holder saves its hits left)
                    if (holder && PersistentApply.HasHits(-value, -HolderHits.Left(holder), holder.isActiveAndEnabled) ||
                        cache && PersistentApply.HasHits(value, RosaryHits.State(cache!), cache!.isActiveAndEnabled)) {
                        return;
                    }

                    var action = sequence
                        ? PersistentApply.ForSequence(value, SequenceState(sequence), sequence.isActiveAndEnabled)
                        : SequenceArrival.Load;
                    if (action == SequenceArrival.Play) {
                        sequence.SetState(value);
                    } else if (action == SequenceArrival.Load) {
                        persistentIntItem.PreSetup();
                    }
                },
                LastIntValue = SceneData.instance.PersistentInts.TryGetValue(
                    persistentItemData.SceneName,
                    persistentItemData.Id,
                    out var saved
                )
                    ? saved.Value
                    : persistentIntItem.GetCurrentValue()
            };

            _persistentFsmData.Add(persistentFsmData);
        }
    }

    /// <summary>(0.3.21) A StateChangeSequence's state now (its stateValue, what its PersistentIntItem saves).</summary>
    private static readonly HarmonyLib.AccessTools.FieldRef<StateChangeSequence, int> SequenceState =
        HarmonyLib.AccessTools.FieldRefAccess<StateChangeSequence, int>("stateValue");

    /// <summary>
    /// Checks if a save update should be sent and send it using the encode function to encode the value of the
    /// changed variable.
    /// </summary>
    /// <param name="name">The name of the variable that was changed.</param>
    /// <param name="encodeFunc">Function to encode the value of the variable to a byte array.</param>
    /// <param name="deltaEncodeFunc">Function to encode the delta value of the variable of the type is applicable.
    /// </param>
    private void CheckSendSaveUpdate(string name, Func<byte[]> encodeFunc, Func<byte[]>? deltaEncodeFunc = null) {
        // If we are not connected or the 'permadeathMode' is 2, meaning we have broken/lost Steel Soul
        if (!_netClient.IsConnected || PlayerData.instance.GetInt("permadeathMode") == 2) {
            return;
        }

        if (!SaveDataMapping.PlayerDataVarProperties.TryGetValue(name, out var varProps)) {
            Logger.Info($"Not in save data values, not sending save update ({name})");
            return;
        }

        if (!varProps.Sync) {
            Logger.Info($"Value should not sync, not sending save update ({name})");
            return;
        }

        // If we should do the scene host check and the player is not scene host, skip sending
        if (!varProps.IgnoreSceneHost && !_entityManager.IsSceneHost) {
            Logger.Info($"Not scene host, but required, not sending save update ({name})");
            return;
        }

        if (!SaveDataMapping.PlayerDataIndices.TryGetValue(name, out var index)) {
            Logger.Info($"Cannot find save data index, not sending save update ({name})");
            return;
        }

        // Only shared values travel as deltas; the server stores a per-player value as it arrives, so an Item value
        // with item sharing off must be sent whole
        var shared = SaveSyncRules.IsShared(
            varProps.Kind,
            varProps.SyncType == SaveDataMapping.SyncType.Server,
            _serverSettings.ItemSharing
        );

        Func<byte[]> toUseEncodeFunc;
        if (varProps.Additive && shared && deltaEncodeFunc != null) {
            toUseEncodeFunc = deltaEncodeFunc;

            Logger.Debug($"Sending \"{name}\" as save update (additive)");
        } else {
            toUseEncodeFunc = encodeFunc;

            Logger.Debug($"Sending \"{name}\" as save update");
        }

        SendSaveUpdate(
            index, toUseEncodeFunc.Invoke(), ClaimHooks.MarkerFor(name, varProps.Kind == SaveKind.Item, null),
            toUseEncodeFunc == deltaEncodeFunc,
            SaveSyncRules.HoldsEvery(name, toUseEncodeFunc == deltaEncodeFunc)
        );
    }

    /// <summary>
    /// (coop) The game's own save, skipped in a friend's game while it plays in the host's world, and answered as saved so
    /// the game's flows that wait for it go on. The friend's progress lives in the host's save (its own values in the
    /// host's mod save); the game saves by itself at a bench and when a quest ends, and a friend's game in co-op is on
    /// profile 0, so it wrote user.dat (slot 0), its restore point and shared.dat into the friend's own save folder.
    /// </summary>
    private void SaveGameUnlessFriend(
        Action<global::GameManager, int, Action<bool>, bool, AutoSaveName> orig,
        global::GameManager self,
        int saveSlot,
        Action<bool> callback,
        bool withAutoSave,
        AutoSaveName autoSaveName
    ) {
        if (_netClient.IsConnected && !IsHostingServer && SkipsFriendSaves()) {
            Logger.Info("Skipped the game's own save: this game plays in the host's world");
            callback?.Invoke(true);
            return;
        }

        orig(self, saveSlot, callback, withAutoSave, autoSaveName);
    }

    /// <summary>
    /// (coop, 0.3.21) Whether an arriving value of a saved object with no handler of its own (a pickup taken in the
    /// other game) loads here at once, through the game's own load.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // pickups_at_once's twin switches it off with a patch
    private static bool LoadsArrivedObjects() => true;

    /// <summary>(coop, 0.4 World A) Whether arriving shared writes follow the server's one order (setpd_once's twin
    /// switches it off with a patch: each game applies whatever arrives, and two writes at once end crossed).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool OrdersWrites() => true;

    /// <summary>(coop) Whether a friend's game skips its own saves while in the host's world.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool SkipsFriendSaves() => true;

    /// <summary>(coop, 0.7.2.1) Whether a join taken while playing leaves the slot of the save played before it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // friend_saves' twin switches it off with a patch
    private static bool LeavesOwnSlot() => true;

    /// <summary>
    /// Send a save update, numbered and held for a minute, so one a dropped connection lost goes out again when this
    /// player joins the same host again.
    /// </summary>
    /// <param name="index">The save data index.</param>
    /// <param name="value">The encoded value.</param>
    /// <param name="claim">(coop) The one-of-a-kind action the change is part of, or "" (decision "The lock";
    /// ClaimHooks.MarkerFor).</param>
    /// <param name="delta">Whether the value is a change to add rather than the new value.</param>
    /// <param name="holdsEvery">Whether it stays held when a later one goes out (SaveSyncRules.HoldsEvery).</param>
    private void SendSaveUpdate(ushort index, byte[] value, string claim, bool delta = false, bool holdsEvery = false) {
        if (!delta) _order.Sent(index); // on its way until the server answers it (SaveOrder)
        _netClient.UpdateManager.SetSaveUpdate(
            index, value, _held.Add(index, value, delta || holdsEvery, Time.unscaledTimeAsDouble, claim), claim
        );
    }

    /// <summary>
    /// The save updates to offer the host at a join: those this game held from the server run it was last in, or
    /// null.
    /// </summary>
    public HeldSaveData? HeldForRejoin() => _held.ForRejoin() is var (runId, updates)
        ? new HeldSaveData {
            RunId = runId,
            Updates = updates.Select(u => new SaveUpdate {
                    Number = u.Number, SaveDataIndex = u.Index, Value = u.Value, Claim = u.Claim
                })
                .ToList()
        }
        : null;

    /// <summary>
    /// Forget the world objects whose part the game destroyed: they throw when read or set (every frame in rooms such
    /// as Library_13, and at a join after leaving a room for the main menu).
    /// </summary>
    private void DropDestroyedPersistents() => _persistentFsmData.RemoveAll(_isDestroyed ??= IsDestroyed);

    // (coop, optimization fix B) made once: a lambda here was a new delegate every frame
    private Predicate<PersistentFsmData?>? _isDestroyed;

    // (0.7 sounds A) a pressure plate's down flag, its plate's look down, and its own Activate (private or protected)
    private static readonly HarmonyLib.AccessTools.FieldRef<PersistentPressurePlate, bool> PlateActivated =
        HarmonyLib.AccessTools.FieldRefAccess<PersistentPressurePlate, bool>("activated");
    private static readonly System.Reflection.MethodInfo PlateDepressed = typeof(PressurePlateBase).GetMethod(
        "SetDepressed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    private static readonly System.Reflection.MethodInfo PlateActivate = typeof(PersistentPressurePlate).GetMethod(
        "Activate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    // (0.6 world A) a silk pod's own break and its broken flag (both private in the game)
    private static readonly System.Reflection.FieldInfo SilkPodDestroyed = typeof(SilkcatcherPlant).GetField(
        "destroyed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    private static readonly System.Reflection.MethodInfo SilkPodBreak = typeof(SilkcatcherPlant).GetMethod(
        "Destroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    /// <summary>(0.4.1) The stored entry to write an arriving value into, apart from a live item's own data
    /// (<see cref="StoredApart"/>): a copy stored in its place if it is one.</summary>
    private PersistentItemData<T> Apart<T>(PersistentItemData<T> stored, Action<PersistentItemData<T>> store)
        where T : IEquatable<T> {
        var entry = StoredApart.Entry(
            stored, _persistentFsmData.Select(d => d.Owner is PersistentItem<T> item && item ? item.ItemData : null),
            s => new PersistentItemData<T> {
                ID = s.ID, SceneName = s.SceneName, IsSemiPersistent = s.IsSemiPersistent, Value = s.Value, Mutator = s.Mutator
            }
        );
        if (ReferenceEquals(entry, stored)) return stored;
        store(entry);
        Logger.Info($"Stored ({stored.ID}, {stored.SceneName}) apart from its live item's own data");
        return entry;
    }

    private bool IsDestroyed(PersistentFsmData? data) {
        if (data?.Owner is not { } owner || owner != null) return false;
        // a bool whose object went in the frame it changed: its stored change still goes out (DroppedChange)
        if (!data.IsInt && SceneData.instance != null) {
            var has = SceneData.instance.PersistentBools.TryGetValue(data.PersistentItemKey.SceneName, data.PersistentItemKey.Id, out var stored);
            if (DroppedChange.Of(has, has && stored.Value, data.LastBoolValue) is { } change) {
                Logger.Info($"Dropped destroyed {data.PersistentItemKey}: stored {change}, last compared {data.LastBoolValue}");
                if (DroppedChange.Sends()) SendBoolChange(data, change);
            }
        }
        return true;
    }

    /// <summary>
    /// (coop, 0.3.21) This game's death or bench rest resets its semi-persistent values (killed Pilgrims) as the game
    /// alone does; first each synced one goes out as a reset, so the server drops it and every other game runs its own
    /// reset (live items too) and the players' games bring them back alike (probe_kill_save: only the resting or dying
    /// player's game had).
    /// </summary>
    private void ResetSemiEverywhere(Action<global::GameManager> orig, global::GameManager self) {
        if (!_applyingSemiReset && _netClient.IsConnected && SemiPersistence.AsAlone() && SceneData.instance != null) {
            var resets = new List<(ushort, byte[])>();
            SceneData.instance.PersistentBools.Mutate(item => {
                var key = new PersistentItemKey { Id = item.ID, SceneName = item.SceneName };
                if (item.IsSemiPersistent && SaveDataMapping.PersistentBoolVarProperties.TryGetValue(key, out var props) &&
                    props.Sync && SaveDataMapping.PersistentBoolIndices.TryGetValue(key, out var index)) {
                    resets.Add((index, SemiPersistence.ResetOf((byte) (item.Value ? 1 : 0))));
                }
            });
            SceneData.instance.PersistentInts.Mutate(item => {
                var key = new PersistentItemKey { Id = item.ID, SceneName = item.SceneName };
                if (item.IsSemiPersistent && SaveDataMapping.PersistentIntVarProperties.TryGetValue(key, out var props) &&
                    props.Sync && SaveDataMapping.PersistentIntIndices.TryGetValue(key, out var index)) {
                    resets.Add((index, SemiPersistence.ResetOf(item.Value)));
                }
            });
            foreach (var (index, value) in resets) {
                SendSaveUpdate(index, value, "");
            }

            Logger.Info($"Semi-persistent values reset in this game: {resets.Count} sent as resets");
        }

        orig(self);
        if (_netClient.IsConnected && SemiPersistence.AsAlone()) LetKeptDeathsGo();
    }

    private static readonly HarmonyLib.AccessTools.FieldRef<PersistentItem<bool>, bool> OverriddenRef =
        HarmonyLib.AccessTools.FieldRefAccess<PersistentItem<bool>, bool>("isValueOverridden");

    /// <summary>
    /// (coop, 0.7.1) After a reset: a death kept on a switched-off original (SetValueOverride: an arrived one, or its
    /// saved one, Entity.KeepSavedDeath) goes with the save's. The item, off, hears no reset of the game's, and leaving
    /// the room saved it dead again for the player who was in it while another rested (killed_stays_dead's bench case).
    /// </summary>
    private static void LetKeptDeathsGo() {
        foreach (var item in Object.FindObjectsByType<PersistentBoolItem>(FindObjectsInactive.Include,
                     FindObjectsSortMode.None)) {
            if (!item.isActiveAndEnabled && item.ItemData.IsSemiPersistent && OverriddenRef(item) &&
                item.GetComponent<HealthManager>()) item.SetValueOverride(false);
        }
    }

    /// <summary>
    /// Whether saved objects that come out after the scene loaded are watched too.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool TracksLateItems() => true;

    /// <summary>(coop, 0.3.21) Whether an enemy another game killed keeps its arrived death in this game's save. Not
    /// inlined: the enemy sweep's twin (--skip-save) skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsArrivedDeaths() => true;

    /// <summary>Whether this player is in the room, their walk in over (not HasFinishedEnteringScene: it keeps the last
    /// room's true through a ChangeToScene).</summary>
    private static bool EnteredRoom() {
        var gm = global::GameManager.SilentInstance;
        return gm != null && !gm.IsInSceneTransition &&
               gm.GameState is (GameState.PLAYING or GameState.PAUSED or GameState.CUTSCENE);
    }

    /// <summary>(coop, 0.6 test PC Task 3) Whether a game room is loaded: not the main menu or another non-play scene.</summary>
    internal static bool RoomLoaded() => !SceneUtil.IsNonGameplayScene(SceneUtil.GetCurrentSceneName());

    /// <summary>(coop, 0.3.21) How many enemies of the loaded rooms save under this id (SSMP's copies have their own).</summary>
    private static int EnemiesWithId(string id, string scene, PersistentBoolItem[]? items = null) {
        var n = 0;
        foreach (var item in items ?? Object.FindObjectsByType<PersistentBoolItem>(FindObjectsInactive.Include,
                     FindObjectsSortMode.None)) {
            if (item.ItemData.ID == id && item.ItemData.SceneName == scene && item.GetComponent<HealthManager>()) n++;
        }

        return n;
    }

    /// <summary>
    /// (coop, 0.3.21) The game saves the room (GameManager.SavePersistentObjects: leaving it, a hazard respawn or a
    /// bench save; a hook on SaveLevelState never ran at a leave): its enemies' ids and this game's scene host role are
    /// noted, and the next update sends the shared ones' deaths (<see cref="SendRoomSavedDeaths"/>). Read here, the
    /// value came from before the room's enemies saved (this handler ran first: the both-killed probe sent one leave
    /// late).
    /// </summary>
    private void OnRoomSaved() {
        if (!_netClient.IsConnected || SceneData.instance == null) return;

        // (coop, 0.5 enemies B) a held change the game saves now goes out before the room's objects save: a win right
        // at the leave left no frame's compare to send it (Hang_04's smash_floor (14) under lag 50)
        foreach (var data in _persistentFsmData.ToList()) {
            if (data is not { IsInt: false, HeldUnsaved: true } || data.Owner == null ||
                !PersistentApply.SendsHeld(true, GameSaves(data.Owner as PersistentBoolItem))) continue;
            Logger.Info($"Now saved by the game, at the room's save: sending the held {data.PersistentItemKey}");
            SendBoolChange(data, data.LastBoolValue);
        }

        // noted as the room was watched: a killed enemy's own object is gone by its leave (only SSMP's copies were found)
        var shared = new Dictionary<PersistentItemKey, (int n, bool semi)>(_roomShared);
        _roomSaved = (shared, _entityManager.IsSceneHost);
    }

    /// <summary>
    /// (coop, 0.3.21) After a room save (<see cref="OnRoomSaved"/>), as the room's scene host: an enemy id two or more
    /// enemies share goes out if its saved value is a death (both killed), the value a game alone keeps; its kill was
    /// held (<see cref="SemiPersistence.HoldsKill"/>), and a False is never sent.
    /// </summary>
    private void SendRoomSavedDeaths() {
        if (_roomSaved is not { } room) return;
        var (shared, host) = room;
        _roomSaved = null;
        if (!_netClient.IsConnected || SceneData.instance == null) return;

        foreach (var (key, (n, semi)) in shared) {
            var stored = SceneData.instance.PersistentBools.TryGetValue(key.SceneName, key.Id, out var saved) &&
                         saved.Value;
            if (!SemiPersistence.SendsLeave(n, stored, host) ||
                !SaveDataMapping.PersistentBoolVarProperties.TryGetValue(key, out var props) || !props.Sync ||
                !SaveDataMapping.PersistentBoolIndices.TryGetValue(key, out var index)) continue;
            Logger.Info($"Sending the room's saved death of {key} ({n} enemies share the id)");
            SendSaveUpdate(
                index, SemiPersistence.Encode(1, semi && SemiPersistence.AsAlone()),
                ClaimHooks.MarkerFor(null, false, $"{key.SceneName}:{key.Id}")
            );
        }
    }

    private static readonly HarmonyLib.AccessTools.FieldRef<PersistentItem<bool>, PlayerDataTest> SaveConditionRef =
        HarmonyLib.AccessTools.FieldRefAccess<PersistentItem<bool>, PlayerDataTest>("saveCondition");

    /// <summary>(coop, 0.5 enemies B) Whether the game saves this item on leaving its room (PersistentItem.SaveState):
    /// its save condition, if it has one, met. A dontSave item still sends: those are copies that show another room's
    /// value (weaver_lift_power_chamber in eight rooms, Coral10rightsidegate in Song_19_entrance; scan_unsaved_items),
    /// whose sends may be the only way a change saved some other way reaches the other games.</summary>
    private static bool GameSaves(PersistentBoolItem? item) {
        if (!item) return true;
        var condition = SaveConditionRef(item!);
        return condition == null || !condition.IsDefined || condition.IsFulfilled;
    }

    /// <summary>
    /// (coop, 0.5 enemies B) The game's FSM wrote a saved bool straight to the save (SetPersistentBoolSaveData: a story
    /// clear-out marks its room's enemies dead): a synced one is sent as this game's change, which SSMP's compare of the
    /// live items never sees (World A's probe_fsm_saves: each game kept them in its own save only).
    /// </summary>
    private void FsmBoolWrite(
        Action<HutongGames.PlayMaker.Actions.SetPersistentBoolSaveData> orig,
        HutongGames.PlayMaker.Actions.SetPersistentBoolSaveData self
    ) {
        orig(self);
        if (!_netClient.IsConnected || SceneData.instance == null) return;

        var key = new PersistentItemKey { Id = self.ID.Value, SceneName = self.SceneName.Value };
        var synced = SaveDataMapping.PersistentBoolVarProperties.TryGetValue(key, out var props) && props.Sync &&
                     SaveDataMapping.PersistentBoolIndices.TryGetValue(key, out _);
        if (!PersistentApply.SendsFsmWrite(synced)) return;
        if (!props!.IgnoreSceneHost && !_entityManager.IsSceneHost) {
            Logger.Info($"Not scene host, not sending the FSM's write of {key}");
            return;
        }

        SaveDataMapping.PersistentBoolIndices.TryGetValue(key, out var index);
        var semi = SceneData.instance.PersistentBools.TryGetValue(key.SceneName, key.Id, out var stored) &&
                   stored.IsSemiPersistent;
        Logger.Info($"The game's FSM wrote {key} = {self.SetValue.Value}: sent");
        SendSaveUpdate(
            index, SemiPersistence.Encode((byte) (self.SetValue.Value ? 1 : 0), semi && SemiPersistence.AsAlone()),
            ClaimHooks.MarkerFor(null, false, $"{key.SceneName}:{key.Id}")
        );
    }

    /// <summary>A saved bool's new value: logged, kept as the last compared, and sent if it is synced.</summary>
    private void SendBoolChange(PersistentFsmData data, bool value) {
        data.LastBoolValue = value;

        var itemData = data.PersistentItemKey;

        Logger.Info($"Value for {itemData} changed to: {value}");

        if (!_netClient.IsConnected) {
            return;
        }

        if (SemiPersistence.HoldsKill(data.Enemies)) {
            Logger.Info($"Held to the room's save: {itemData} ({data.Enemies} enemies share the id)");
            return;
        }

        // (coop, 0.5 enemies B) one the game itself does not save stays out of the shared save, as the game alone keeps it
        data.HeldUnsaved = false;
        if (!PersistentApply.SendsChange(GameSaves(data.Owner as PersistentBoolItem))) {
            Logger.Info($"Not saved by the game (its save condition): not sending {itemData}");
            data.HeldUnsaved = true;
            return;
        }

        if (!SaveDataMapping.PersistentBoolVarProperties.TryGetValue(itemData, out var varProps) ||
            !varProps.Sync) {
            Logger.Info(
                $"Not in persistent bool save data values or false in sync props, not sending save update ({itemData.Id}, {itemData.SceneName})"
            );
            return;
        }

        // If we should do the scene host check and the player is not scene host, skip sending
        if (!varProps.IgnoreSceneHost && !_entityManager.IsSceneHost) {
            Logger.Info(
                $"Not scene host, not sending persistent bool save update ({itemData.Id}, {itemData.SceneName})"
            );
            return;
        }

        if (!SaveDataMapping.PersistentBoolIndices.TryGetValue(itemData, out var index)) {
            Logger.Info(
                $"Cannot find persistent bool save data index, not sending save update ({itemData.Id}, {itemData.SceneName})"
            );
            return;
        }

        Logger.Info($"Sending persistent bool ({itemData.Id}, {itemData.SceneName}) as save update");

        SendSaveUpdate(
            index, SemiPersistence.Encode((byte) (value ? 1 : 0), data.Semi && SemiPersistence.AsAlone()),
            ClaimHooks.MarkerFor(null, false, $"{itemData.SceneName}:{itemData.Id}")
        );
    }

    /// <summary>
    /// Called every unity update. Used to check for changes in the GeoRock/PersistentInt/PersistentBool FSMs.
    /// </summary>
    private void OnUpdatePersistents() {
        SendRoomSavedDeaths();
        DropDestroyedPersistents();

        // (coop, 0.3.21) another game's death or bench rest: this game resets as its own would, live items too (the
        // game alone's ResetSemiPersistentObjects), once for the burst of values
        if (_semiResetDue && global::GameManager.instance is { } gameManager) {
            _semiResetDue = false;
            _applyingSemiReset = true;
            try {
                gameManager.ResetSemiPersistentItems();
                Logger.Info("Semi-persistent values reset as another game's death or bench rest did");
            } finally {
                _applyingSemiReset = false;
            }
        }

        using var enumerator = _persistentFsmData.GetEnumerator();

        while (enumerator.MoveNext()) {
            var persistentFsmData = enumerator.Current;
            if (persistentFsmData == null) {
                continue;
            }

            persistentFsmData.Tick?.Invoke();

            if (persistentFsmData.IsInt) {
                var value = persistentFsmData.GetCurrentInt.Invoke();
                if (persistentFsmData.Held.Due(Time.unscaledTime, value) is { } held) {
                    Logger.Info($"Geo rock {persistentFsmData.PersistentItemKey} set to the scene host's {held} (this game had {value})");
                    persistentFsmData.SetCurrentInt.Invoke(held);
                    persistentFsmData.LastIntValue = held;
                    continue;
                }

                if (value == persistentFsmData.LastIntValue) {
                    continue;
                }

                persistentFsmData.LastIntValue = value;

                var itemData = persistentFsmData.PersistentItemKey;

                Logger.Info($"Value for {itemData} changed to: {value}");

                if (!_netClient.IsConnected) {
                    continue;
                }

                if (SaveDataMapping.GeoRockBools.TryGetValue(itemData, out var shouldSync) && shouldSync) {
                    if (!_entityManager.IsSceneHost) {
                        Logger.Info(
                            $"Not scene host, not sending geo rock save update ({itemData.Id}, {itemData.SceneName})"
                        );
                        continue;
                    }

                    if (!SaveDataMapping.GeoRockIndices.TryGetValue(itemData, out var index)) {
                        Logger.Info(
                            $"Cannot find geo rock save data index, not sending save update ({itemData.Id}, {itemData.SceneName})"
                        );
                        continue;
                    }

                    Logger.Info($"Sending geo rock ({itemData.Id}, {itemData.SceneName}) as save update");

                    SendSaveUpdate(index, [(byte) value], ClaimHooks.MarkerFor(null, false, $"{itemData.SceneName}:{itemData.Id}"));
                } else if (
                    SaveDataMapping.PersistentIntVarProperties.TryGetValue(itemData, out var varProps) &&
                    varProps.Sync
                ) {
                    // If we should do the scene host check and the player is not scene host, skip sending
                    if (!varProps.IgnoreSceneHost && !_entityManager.IsSceneHost) {
                        Logger.Info(
                            $"Not scene host, not sending persistent int save update ({itemData.Id}, {itemData.SceneName})"
                        );
                        continue;
                    }

                    if (!SaveDataMapping.PersistentIntIndices.TryGetValue(itemData, out var index)) {
                        Logger.Info(
                            $"Cannot find persistent int save data index, not sending save update ({itemData.Id}, {itemData.SceneName})"
                        );
                        continue;
                    }

                    Logger.Info($"Sending persistent int ({itemData.Id}, {itemData.SceneName}) as save update");

                    SendSaveUpdate(
                        index, SemiPersistence.Encode(value, persistentFsmData.Semi && SemiPersistence.AsAlone()),
                        ClaimHooks.MarkerFor(null, false, $"{itemData.SceneName}:{itemData.Id}")
                    );
                } else {
                    Logger.Info("Cannot find persistent int/geo rock data bool, not sending save update");
                }
            } else {
                var value = persistentFsmData.GetCurrentBool.Invoke();
                // (coop, 0.5 enemies B) a change held while the game did not save it goes out once it does
                if (persistentFsmData.HeldUnsaved && value == persistentFsmData.LastBoolValue &&
                    PersistentApply.SendsHeldEachFrame() &&
                    PersistentApply.SendsHeld(true, GameSaves(persistentFsmData.Owner as PersistentBoolItem))) {
                    Logger.Info($"Now saved by the game: sending the held {persistentFsmData.PersistentItemKey}");
                    SendBoolChange(persistentFsmData, value);
                    continue;
                }

                if (value == persistentFsmData.LastBoolValue) {
                    continue;
                }

                SendBoolChange(persistentFsmData, value);
            }
        }

        // A saved object the story brings out after the room loaded (Bonetown's Fixer Pilgrim and its talk count) is
        // watched from then on, or its changes never reach the other players. It is looked for after the compare above,
        // so its first compare comes a frame later, once its Start has loaded its saved value: switched on in this
        // frame, it still holds its default, which would go out as a change.
        if (TracksLateItems() && Time.unscaledTime >= _nextPersistentLook) {
            _nextPersistentLook = Time.unscaledTime + 0.5f;
            WatchPersistents(_persistentScene);
        }
    }

    /// <summary>
    /// Called every unity update. Used to check for changes in non-primitive variables in the PlayerData.
    /// </summary>
    private void OnUpdateCompounds() {
        void CheckUpdates<TVar, TCheck>(
            List<string?> variableNames,
            Dictionary<string?, TCheck> checkDict,
            Func<TVar, TCheck> newCheckFunc,
            Func<TCheck, TCheck, bool> changeFunc,
            Func<object, object, byte[]> deltaEncodeFunc = null
        ) {
            foreach (var varName in variableNames) {
                // Get current value from player data based on the variable name
                if (!CompoundFields.TryGetValue(varName!, out var field)) {
                    CompoundFields[varName!] = field = typeof(PlayerData).GetField(varName);
                }

                var currentValue = (TVar) field.GetValue(PlayerData.instance);
                // Get the value with which to check whether this current value is new or not
                // In some cases this is the same value, in others this is a hash of the value
                var currentCheckValue = newCheckFunc.Invoke(currentValue);

                // Check if the dictionary contains the last value to check against
                if (!checkDict.TryGetValue(varName, out var lastCheckValue)) {
                    // If not, we put the value in the dictionary and continue
                    checkDict[varName] = currentCheckValue;
                    continue;
                }

                // Invoke the change function to check whether there is a difference between the current and last value
                if (!changeFunc(currentCheckValue, lastCheckValue)) {
                    continue;
                }

                Logger.Debug($"Compound variable ({varName}) changed value");

                // Since the value changed, we update it in the dictionary
                checkDict[varName] = currentCheckValue;

                SendCompound(varName!, currentValue, deltaEncodeFunc);
            }
        }

        CheckUpdates<List<string>, int>(
            SaveDataMapping.StringListVariables,
            _listHashes,
            GetListHashCode,
            (hash1, hash2) => hash1 != hash2,
            (currentValue, lastValue) => {
                var currentList = currentValue as List<string> ?? [];
                var lastList = lastValue as List<string> ?? [];

                // TODO: also allow for negative updates, where something is deleted from the list
                // this also holds for the other two lambdas below
                var deltaList = currentList.Except(lastList).ToList();

                Logger.Debug(
                    $"String list var updated, currentList: {string.Join(", ", currentList)}, lastList: {string.Join(", ", lastList)}, deltaList: {string.Join(", ", deltaList)}"
                );

                return EncodeSaveDataValue(null, deltaList);
            }
        );

        CheckUpdates<BossSequenceDoor.Completion, BossSequenceDoor.Completion>(
            SaveDataMapping.BossSequenceDoorCompletionVariables,
            _bsdCompHashes,
            bsdComp => bsdComp,
            (b1, b2) =>
                b1.canUnlock != b2.canUnlock ||
                b1.unlocked != b2.unlocked ||
                b1.completed != b2.completed ||
                b1.allBindings != b2.allBindings ||
                b1.noHits != b2.noHits ||
                b1.boundNail != b2.boundNail ||
                b1.boundShell != b2.boundShell ||
                b1.boundCharms != b2.boundCharms ||
                b1.boundSoul != b2.boundSoul
        );

        CheckUpdates<BossStatue.Completion, BossStatue.Completion>(
            SaveDataMapping.BossStatueCompletionVariables,
            _bsCompHashes,
            bsComp => bsComp,
            (b1, b2) =>
                b1.hasBeenSeen != b2.hasBeenSeen ||
                b1.isUnlocked != b2.isUnlocked ||
                b1.completedTier1 != b2.completedTier1 ||
                b1.completedTier2 != b2.completedTier2 ||
                b1.completedTier3 != b2.completedTier3 ||
                b1.seenTier3Unlock != b2.seenTier3Unlock ||
                b1.usingAltVersion != b2.usingAltVersion
        );

        CheckUpdates<List<Vector3>, int>(
            SaveDataMapping.VectorListVariables,
            _listHashes,
            GetListHashCode,
            (hash1, hash2) => hash1 != hash2,
            (currentValue, lastValue) => {
                var currentList = currentValue as List<Vector3> ?? [];
                var lastList = lastValue as List<Vector3> ?? [];

                var deltaList = currentList.Except(lastList).ToList();

                Logger.Debug(
                    $"Vector3 list var updated, currentList: {string.Join(", ", currentList)}, lastList: {string.Join(", ", lastList)}, deltaList: {string.Join(", ", deltaList)}"
                );

                return EncodeSaveDataValue(null, deltaList);
            }
        );

        CheckUpdates<List<int>, int>(
            SaveDataMapping.IntListVariables,
            _listHashes,
            GetListHashCode,
            (hash1, hash2) => hash1 != hash2,
            (currentValue, lastValue) => {
                var currentList = currentValue as List<int> ?? [];
                var lastList = lastValue as List<int> ?? [];

                var deltaList = currentList.Except(lastList).ToList();

                Logger.Debug(
                    $"Integer list var updated, currentList: {string.Join(", ", currentList)}, lastList: {string.Join(", ", lastList)}, deltaList: {string.Join(", ", deltaList)}"
                );

                return EncodeSaveDataValue(null, deltaList);
            }
        );

        CheckUpdates<HashSet<string>, int>(
            HashSetVariables,
            _listHashes,
            hashSet => ListHash.Of(hashSet),
            (hash1, hash2) => hash1 != hash2,
            (currentValue, lastValue) => {
                var currentSet = currentValue as HashSet<string> ?? [];
                var lastSet = lastValue as HashSet<string> ?? [];

                var deltaList = currentSet.Except(lastSet).ToList();

                Logger.Debug(
                    $"HashSet string var updated, currentSet: {string.Join(", ", currentSet)}, lastSet: {string.Join(", ", lastSet)}, deltaList: {string.Join(", ", deltaList)}"
                );

                return EncodeSaveDataValue(null, deltaList);
            }
        );
    }

    /// <summary>
    /// (coop, optimization fix B) A changed compound variable sent. Its own method so that OnUpdateCompounds' loop captures
    /// nothing: with these lambdas in the loop, every variable made a closure object every frame (save_allocs: 655 bytes a
    /// call, test PC job 35).
    /// </summary>
    private void SendCompound<TVar>(string varName, TVar currentValue, Func<object, object, byte[]>? deltaEncodeFunc) {
        if (deltaEncodeFunc == null) {
            CheckSendSaveUpdate(varName, () => EncodeSaveDataValue(varName, currentValue));
            return;
        }

        var lastValue = _lastPlayerData.GetVariable<TVar>(varName);

        CheckSendSaveUpdate(
            varName,
            () => EncodeSaveDataValue(varName, currentValue),
            () => deltaEncodeFunc.Invoke(currentValue!, lastValue!)
        );

        // Also update the current value in the PlayerData instance for last values
        // We copy the value, because otherwise it will be updated whenever the list is updated
        _lastPlayerData.SetVariable(varName, (TVar) GetCompoundCopy(currentValue));
    }

    /// <summary>
    /// Callback method for when a save update is received.
    /// </summary>
    /// <param name="saveUpdate">The save update that was received.</param>
    public void UpdateSaveWithData(SaveUpdate saveUpdate) {
        var index = saveUpdate.SaveDataIndex;
        var value = saveUpdate.Value;

        // (coop, 0.4 World A) one order, the server's arrival: the answer to this game's own write applies another's
        // held behind it, and another's write older than what this game has is not applied (SaveOrder)
        if (saveUpdate.Own) {
            if (OrdersWrites() && _order.Own(index, saveUpdate.Number) is { } later) {
                Logger.Info($"Save index {index}: another game's write ordered after this game's own, applied now");
                UpdateSaveWithData(index, later);
            }

            return;
        }

        if (OrdersWrites() && !_order.Other(index, saveUpdate.Number, value)) {
            Logger.Info($"Save index {index}: another game's write {saveUpdate.Number} held or older, not applied now");
            return;
        }

        Logger.Info($"Received save update for index: {index}");

        // (0.7.1 hits) not a value: the number of a friend's loadout, behind the changes that friend sent before it
        if (IsHostingServer && SaveDataMapping.PlayerDataIndices.TryGetValue(index, out var own) && own == Loadout.FieldName) {
            LoadoutSettled?.Invoke(BitConverter.ToInt32(value, 0));
            return;
        }

        // (coop) The server's value for this player's refused change of a one-of-a-kind action (decision "The lock"):
        // applied to this player's own values too (its money back), which the hosting player's game otherwise keeps
        if (saveUpdate.Claim.Length > 0) {
            Logger.Info($"The server put back save index {index}: {saveUpdate.Claim} is another player's");
            ClaimHooks.PutBack(saveUpdate.Claim);
        }

        _putBack = saveUpdate.Claim.Length > 0;
        try {
            UpdateSaveWithData(index, value);
        } finally {
            _putBack = false;
        }
    }

    /// <summary>
    /// Keep each arrived death on its switched-off enemy (one with a HealthManager), by one search of every loaded
    /// object, switched-off ones too.
    /// </summary>
    private static void KeepArrivedDeaths(ICollection<(string Id, string SceneName)> deaths) {
        foreach (var item in Object.FindObjectsByType<PersistentBoolItem>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None
                 )) {
            if (deaths.Contains((item.ItemData.ID, item.ItemData.SceneName)) && item.GetComponent<HealthManager>()) {
                item.SetValueOverride(true);
                Logger.Info($"Arrived death kept on the switched-off ({item.ItemData.ID}, {item.ItemData.SceneName})");
            }
        }
    }

    /// <summary>
    /// Set the save data from the given CurrentSave by overriding all values.
    /// </summary>
    /// <param name="currentSave">The save data to set.</param>
    public void SetSaveWithData(CurrentSave currentSave) {
        if (IsHostingServer) {
            Logger.Info("Received current save, but player is hosting, not updating");
            return;
        }

        // (0.7.2.1) A join from the menu is on slot 0. One taken while playing kept the slot of the save played before
        // it: the quit from the pause menu saves once SSMP has disconnected, and wrote the host's world over that save.
        // Loading a slot sets it again.
        if (LeavesOwnSlot()) global::GameManager.instance.profileID = 0;

        Logger.Info("Received current save, updating...");

        // The objects still watched are of rooms this game was in before the join, destroyed ones too: setting one threw
        // and stopped the join before it entered the game. Forgotten unsent (0.7.3 saves): dropped as the frame's check
        // drops one, a chest the friend had opened alone went out as a change and opened in the host's world
        _persistentFsmData.Clear();
        _persistentRoom = null; // nor is the join's room a reload of the one left (SendReloaded)

        try {
            if (RoomLoaded() && SaveSyncRules.LeavesOwnWorld()) LeaveOwnWorld(currentSave);
        } catch (Exception e) {
            Logger.Error($"Could not leave the save played before the join:\n{e}");
        }

        // (0.3.22) One value that can't be applied is skipped, not the whole join (SaveSyncRules.ApplyEach)
        // and logged as an error: CoopQA's error log keeps only Error and Fatal, so a Warn would pass every check unseen
        // (0.3.23 K8) the snapshot's values are a load: their refreshes are a load's (SaveChanges.Refreshes)
        _keptLoadout = null;
        try {
            if (Loadout.Keeps()) Loadout.StartFresh();
        } catch (Exception e) {
            Logger.Error($"Could not clear the loadout before the join's values:\n{e}");
        }

        _joining = true;
        JoinDeathsKept = 0;
        try {
            SaveSyncRules.ApplyEach(
                currentSave.SaveData,
                UpdateSaveWithData,
                (index, e) => Logger.Error($"Could not apply save data with index {index}, skipping:\n{e}")
            );
            if (_arrivedDeaths.Count > 0) {
                JoinDeathsKept = _arrivedDeaths.Count;
                Logger.Info($"(coop) The join's {JoinDeathsKept} arrived deaths kept by one search");
                try {
                    KeepArrivedDeaths(_arrivedDeaths);
                } catch (Exception e) {
                    Logger.Error($"Could not keep the join's {_arrivedDeaths.Count} arrived deaths:\n{e}");
                }
            }
        } finally {
            _joining = false;
            _arrivedDeaths.Clear();
        }

        // (0.7.1 hits) last: the crests' unlocks above make their slots new. If it can't be put on, nothing is sent over it
        try {
            if (_keptLoadout != null && Loadout.Keeps()) Loadout.PutOn(_keptLoadout);
            Loadout.WearsNewest();
            _loadout.Joined(PlayerData.instance, Loadout.Read());
        } catch (Exception e) {
            Logger.Error($"Could not put on the kept loadout, it stays in the host's save as it is:\n{e}");
        }
    }

    /// <summary>
    /// (0.7.3 saves) A join accepted while playing (a Steam invite or a friend's-list join) starts from nothing, as one
    /// from the menu does, where the game's quit has cleared both (QuitToMenu): this player's own broken walls, pulled
    /// levers and taken things stood in the host's world, as the host's save says nothing of a thing nobody touched.
    /// The room being left would save its objects once more as the continue leaves it, so they no longer do.
    /// </summary>
    private void LeaveOwnWorld(CurrentSave joined) {
        SceneData.instance.Reset();
        var gm = global::GameManager.instance;
        var saves = (Action?) HarmonyLib.AccessTools.Field(typeof(global::GameManager), nameof(gm.SavePersistentObjects))
            .GetValue(gm);
        foreach (var save in saves?.GetInvocationList() ?? []) {
            if (save.Target is MonoBehaviour) gm.SavePersistentObjects -= (Action) save; // not SaveManager's own
        }

        var fresh = new PlayerData();
        var left = SaveSyncRules.LeftOut(
            SaveDataMapping.PlayerDataVarProperties.Where(v => v.Value.Sync).Select(v => v.Key),
            name => SaveDataMapping.PlayerDataIndices.TryGetValue(name, out var index) && joined.SaveData.ContainsKey(index)
        ).ToList();
        foreach (var name in left) {
            var field = typeof(PlayerData).GetField(name);
            field?.SetValue(PlayerData.instance, field.GetValue(fresh));
        }
        ResetLastPlayerData(); // OnConnect read the old values: starting over is no change to send

        Logger.Info($"(coop) Left the save played before the join; {left.Count} values the host's save has not start over");
    }

    /// <summary>
    /// Update the local save with the given data (index and encoded value).
    /// </summary>
    /// <param name="index">The index of the save data.</param>
    /// <param name="encodedValue">A byte array containing the encoded value of the save data.</param>
    /// <exception cref="NotImplementedException">Thrown when the type belonging to the save data cannot be decoded
    /// due to a missing implementation.</exception>
    private void UpdateSaveWithData(ushort index, byte[] encodedValue) {
        var pd = PlayerData.instance;
        var sceneData = SceneData.instance;

        if (SaveDataMapping.PlayerDataIndices.TryGetValue(index, out var name)) {
            if (CheckPlayerSpecificHosting(SaveDataMapping.PlayerDataVarProperties, name)) {
                return;
            }

            Logger.Info($"Received save update ({index}, {name})");

            if (name == Loadout.FieldName) {
                if (_joining) _keptLoadout = (byte[]?) DecodeSaveDataValue(name, encodedValue);
                return;
            }

            if (ComplexFieldSpecs.All.ContainsKey(name)) {
                ApplyComplexUpdate(name, (byte[]) DecodeSaveDataValue(name, encodedValue));
                return;
            }

            var decodedObject = DecodeSaveDataValue(name, encodedValue);
            // (coop, 0.3.22) the value before the arrival: an unchanged one is not refreshed (SaveChanges.Refreshes)
            var own = SaveChanges.Refreshed(name) ? typeof(PlayerData).GetField(name)?.GetValue(pd) : null;

            switch (decodedObject) {
                case bool decodedBool:
                    _lastPlayerData?.SetBool(name, decodedBool);
                    pd.SetBool(name, decodedBool);
                    if (SaveSyncRules.LooksIntoRooms(_joining, RoomLoaded())) {
                        FleaArrival.Apply(name, decodedBool);
                        TollArrival.Apply(name, decodedBool);
                        GrindleArrival.Apply(name, decodedBool);
                        MelodyArrival.Apply(name, decodedBool);
                    }

                    break;
                case float decodedFloat:
                    _lastPlayerData?.SetFloat(name, decodedFloat);
                    pd.SetFloat(name, decodedFloat);
                    break;
                case int decodedInt:
                    _lastPlayerData?.SetInt(name, decodedInt);
                    pd.SetInt(name, decodedInt);
                    break;
                case long decodedLong:
                    _lastPlayerData?.SetVariable(name, decodedLong);
                    pd.SetVariable(name, decodedLong);
                    break;
                case ulong decodedULong:
                    _lastPlayerData?.SetVariable(name, decodedULong);
                    pd.SetVariable(name, decodedULong);
                    break;
                case uint decodedUInt:
                    _lastPlayerData?.SetVariable(name, decodedUInt);
                    pd.SetVariable(name, decodedUInt);
                    break;
                case short decodedShort:
                    _lastPlayerData?.SetVariable(name, decodedShort);
                    pd.SetVariable(name, decodedShort);
                    break;
                case ushort decodedUShort:
                    _lastPlayerData?.SetVariable(name, decodedUShort);
                    pd.SetVariable(name, decodedUShort);
                    break;
                case double decodedDouble:
                    _lastPlayerData?.SetVariable(name, decodedDouble);
                    pd.SetVariable(name, decodedDouble);
                    break;
                case string decodedString:
                    _lastPlayerData?.SetString(name, decodedString);
                    pd.SetString(name, decodedString);
                    break;
                case Vector2 decodedVec2:
                    _lastPlayerData?.SetVariable(name, decodedVec2);
                    pd.SetVariable(name, decodedVec2);
                    break;
                case Vector3 decodedVec3:
                    _lastPlayerData?.SetVector3(name, decodedVec3);
                    pd.SetVector3(name, decodedVec3);
                    break;
                case List<string> decodedStringList:
                    // First set the new string list hash, so we don't trigger an update and subsequently a feedback
                    // loop
                    _listHashes[name] = GetListHashCode(decodedStringList);
                    _lastPlayerData?.SetVariable(name, (List<string>) GetCompoundCopy(decodedStringList));
                    pd.SetVariable(name, decodedStringList);
                    break;
                case BossSequenceDoor.Completion decodedBsdComp:
                    // First set the new bsdComp obj in the dict, so we don't trigger an update and subsequently a
                    // feedback loop
                    _bsdCompHashes[name] = decodedBsdComp;
                    _lastPlayerData?.SetVariable(name, (BossSequenceDoor.Completion) GetCompoundCopy(decodedBsdComp));
                    pd.SetVariable(name, decodedBsdComp);
                    break;
                case BossStatue.Completion decodedBsComp:
                    // First set the new bsComp obj in the dict, so we don't trigger an update and subsequently a
                    // feedback loop
                    _bsCompHashes[name] = decodedBsComp;
                    _lastPlayerData?.SetVariable(name, (BossStatue.Completion) GetCompoundCopy(decodedBsComp));
                    pd.SetVariable(name, decodedBsComp);
                    break;
                case List<Vector3> decodedVec3List:
                    // First set the new string list hash, so we don't trigger an update and subsequently a feedback
                    // loop
                    _listHashes[name] = GetListHashCode(decodedVec3List);
                    _lastPlayerData?.SetVariable(name, (List<Vector3>) GetCompoundCopy(decodedVec3List));
                    pd.SetVariable(name, decodedVec3List);
                    break;
                case MapZone decodedMapZone:
                    _lastPlayerData?.SetVariable(name, decodedMapZone);
                    pd.SetVariable(name, decodedMapZone);
                    break;
                case List<int> decodedIntList:
                    // First set the new string list hash, so we don't trigger an update and subsequently a feedback
                    // loop
                    _listHashes[name] = GetListHashCode(decodedIntList);
                    _lastPlayerData?.SetVariable(name, (List<int>) GetCompoundCopy(decodedIntList));
                    pd.SetVariable(name, decodedIntList);
                    break;
                case byte[] decodedBytes: {
                    var copy = decodedBytes.ToArray();
                    _lastPlayerData?.SetVariable(name, copy.ToArray());
                    pd.SetVariable(name, copy);
                    break;
                }
                case HashSet<string> decodedHashSet: {
                    var listRepresentation = decodedHashSet.ToList();
                    _listHashes[name] = GetListHashCode(listRepresentation);
                    _lastPlayerData?.SetVariable(name, (HashSet<string>) GetCompoundCopy(decodedHashSet));
                    pd.SetVariable(name, decodedHashSet);
                    break;
                }
                case null: {
                    // The sender's value was never set (a null string or list): set ours to null too
                    var field = typeof(PlayerData).GetField(name);
                    if (_lastPlayerData != null) {
                        field?.SetValue(_lastPlayerData, null);
                    }

                    field?.SetValue(pd, null);
                    break;
                }
                default: {
                    if (decodedObject.GetType().IsEnum) {
                        SetEnum(_lastPlayerData, name, decodedObject);
                        SetEnum(pd, name, decodedObject);
                    } else {
                        throw new ArgumentException($"Could not decode type: {decodedObject.GetType()}");
                    }

                    break;
                }
            }

            _saveChanges.ApplyPlayerDataSaveChange(name, own, decodedObject, _joining);
        }

        if (SaveDataMapping.GeoRockIndices.TryGetValue(index, out var itemData)) {
            var value = encodedValue[0];

            Logger.Info($"Received geo rock save update: {itemData.Id}, {itemData.SceneName}, {value}");

            foreach (var persistentFsmData in _persistentFsmData) {
                var existingItemData = persistentFsmData.PersistentItemKey;

                if (existingItemData.Id == itemData.Id && existingItemData.SceneName == itemData.SceneName) {
                    if (!GeoRockHold.PaysNow(_joining, EnteredRoom())) {
                        Logger.Info($"  before this player was in the room: set to {value}, nothing paid");
                        persistentFsmData.SetIntUnpaid?.Invoke(value);
                        persistentFsmData.LastIntValue = persistentFsmData.GetCurrentInt.Invoke();
                    } else if (GeoRockHold.Holds()) {
                        persistentFsmData.Held.Received(value, Time.unscaledTime);
                    } else {
                        persistentFsmData.SetCurrentInt.Invoke(value);
                        persistentFsmData.LastIntValue = value;
                    }
                }
            }

            sceneData.SaveMyState(
                new GeoRockData {
                    id = itemData.Id,
                    sceneName = itemData.SceneName,
                    hitsLeft = value
                }
            );
        } else if (SaveDataMapping.PersistentBoolIndices.TryGetValue(index, out itemData)) {
            if (CheckPlayerSpecificHosting(SaveDataMapping.PersistentBoolVarProperties, itemData)) {
                return;
            }

            var value = encodedValue[0] == 1;
            var kind = SemiPersistence.KindOf(encodedValue);

            Logger.Info($"Received persistent bool save update: {itemData.Id}, {itemData.SceneName}, {value} (kind {kind})");

            // (coop) another game's death or bench rest reset it: the room's next load has it back, as in that game
            if (kind == SemiPersistence.Reset) {
                sceneData.PersistentBools.Remove(itemData.SceneName, itemData.Id);
                _semiResetDue = true;
                return;
            }

            // The game loads a room's objects from SceneData when the room is entered
            if (sceneData.PersistentBools.TryGetValue(itemData.SceneName, itemData.Id, out var savedBool)) {
                savedBool = Apart(savedBool, sceneData.PersistentBools.SetValue);
                savedBool.Value = value;
                if (kind == SemiPersistence.Semi) savedBool.IsSemiPersistent = true;
            } else {
                sceneData.PersistentBools.SetValue(
                    new PersistentItemData<bool> {
                        ID = itemData.Id, SceneName = itemData.SceneName, Value = value,
                        IsSemiPersistent = kind == SemiPersistence.Semi
                    }
                );
            }

            var matched = false;
            foreach (var persistentFsmData in _persistentFsmData) {
                var existingItemData = persistentFsmData.PersistentItemKey;

                if (PersistentApply.Takes(existingItemData.Equals(itemData), persistentFsmData.IsInt, false)) {
                    Logger.Debug($"Setting last bool value for {existingItemData} to {value}");
                    persistentFsmData.SetCurrentBool.Invoke(value);
                    // What the object shows now: if it ignored the value, that must not go back out as a change
                    persistentFsmData.LastBoolValue = persistentFsmData.GetCurrentBool.Invoke();
                    matched = true;
                }
            }

            // (coop, 0.3.21) a following game keeps the original enemy switched off, which the scan of items skips:
            // its own save on leaving the room wrote it alive over the arrived death (Bone_04's Rock Roller,
            // e-arrived-green-p3-2), so the death is kept on it here. Not for the join's snapshot with no room loaded
            // (0.7.1 K6): a save far into the game has thousands of these, each searching every loaded object, 3 to 4 s
            if (!matched && value && KeepsArrivedDeaths() && !SaveDataMapping.BlackThreadRolls.Contains(itemData) &&
                SaveSyncRules.LooksIntoRooms(_joining, RoomLoaded())) {
                if (SaveSyncRules.WaitsForSnapshotEnd(_joining)) _arrivedDeaths.Add((itemData.Id, itemData.SceneName));
                else KeepArrivedDeaths([(itemData.Id, itemData.SceneName)]);
            }

            _saveChanges.ApplyPersistentValueSaveChange(itemData);
        } else if (SaveDataMapping.PersistentIntIndices.TryGetValue(index, out itemData)) {
            if (CheckPlayerSpecificHosting(SaveDataMapping.PersistentIntVarProperties, itemData)) {
                return;
            }

            var value = SemiPersistence.IntOf(encodedValue);
            var kind = SemiPersistence.KindOf(encodedValue);

            Logger.Info($"Received persistent int save update: {itemData.Id}, {itemData.SceneName}, {value} (kind {kind})");

            if (kind == SemiPersistence.Reset) {
                sceneData.PersistentInts.Remove(itemData.SceneName, itemData.Id);
                _semiResetDue = true;
                return;
            }

            if (sceneData.PersistentInts.TryGetValue(itemData.SceneName, itemData.Id, out var savedInt)) {
                savedInt = Apart(savedInt, sceneData.PersistentInts.SetValue);
                savedInt.Value = value;
                if (kind == SemiPersistence.Semi) savedInt.IsSemiPersistent = true;
            } else {
                sceneData.PersistentInts.SetValue(
                    new PersistentItemData<int> {
                        ID = itemData.Id, SceneName = itemData.SceneName, Value = value,
                        IsSemiPersistent = kind == SemiPersistence.Semi
                    }
                );
            }

            foreach (var persistentFsmData in _persistentFsmData) {
                var existingItemData = persistentFsmData.PersistentItemKey;

                if (PersistentApply.Takes(existingItemData.Equals(itemData), persistentFsmData.IsInt, true)) {
                    persistentFsmData.SetCurrentInt.Invoke(value);
                    persistentFsmData.LastIntValue = persistentFsmData.GetCurrentInt.Invoke();
                }
            }

            _saveChanges.ApplyPersistentValueSaveChange(itemData);
        }

        // Do the checks for whether the player is hosting and the received save data is player specific and should
        // thus be ignored. Returns true if the data should be ignored, false otherwise.
        bool CheckPlayerSpecificHosting<TKey>(Dictionary<TKey, SaveDataMapping.VarProperties> dict, TKey value) {
            if (!IsHostingServer || _putBack) {
                return false;
            }

            if (!dict.TryGetValue(value, out var varProps)) {
                return true;
            }

            if (SaveSyncRules.IsShared(
                    varProps.Kind,
                    varProps.SyncType == SaveDataMapping.SyncType.Server,
                    _serverSettings.ItemSharing
                )) {
                return false;
            }

            Logger.Info($"Received player specific save update ({index}, {name}), but player is hosting");
            return true;
        }
    }

    /// <summary>
    /// Encode a save data value by first recasting HK/Unity internal types to SSMP types and then using the EncodeUtil.
    /// </summary>
    /// <param name="name">The name of the save data variable.</param>
    /// <param name="value">The object to encode, which should be part of save data.</param>
    /// <returns>A byte array containing the encoded data.</returns>
    private static byte[] EncodeSaveDataValue(string? name, object? value) {
        // First cast HK or Unity internal types to SSMP types, this is to make sure we can use our internal
        // EncodeUtil to encode all types. This util is also used on the server side, where (in the case of the
        // standalone server) we have no reference of HK or Unity internal types
        var casted = value switch {
            Vector2 v => (Math.Vector2) v,
            Vector3 v => (Math.Vector3) v,
            MapZone m => (Serialization.MapZone) m,
            BossStatue.Completion c => (BossStatueCompletion) c,
            BossSequenceDoor.Completion c => (BossSequenceDoorCompletion) c,
            List<Vector3> l => l.Select(v => (Math.Vector3) v).ToList(),
            _ => value
        };

        return EncodeUtil.EncodeSaveDataValue(casted, name);
    }

    /// <summary>
    /// A received enum (the caravan's stop, the Bell Beast's station) set on its player data field. PlayerData's
    /// generic SetVariable took it as an object, and its field lookup wants the field's own type: no shared enum landed.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin (enum_sync) switches it off with a patch
    private static void SetEnum(PlayerData? data, string name, object value) {
        if (data != null) {
            typeof(PlayerData).GetField(name)?.SetValue(data, value);
        }
    }

    /// <summary>
    /// Decode a save data value by first using the EncodeUtil and then recasting SSMP types to SS/Unity internal types. 
    /// </summary>
    /// <param name="name">The name of the save data variable.</param>
    /// <param name="encodedValue">A byte array containing the encoded data.</param>
    /// <returns>The decoded object.</returns>
    private static object? DecodeSaveDataValue(string? name, byte[] encodedValue) {
        var val = EncodeUtil.DecodeSaveDataValue(name, encodedValue);

        // Now we cast SSMP types to SS or Unity internal types, this is to make sure we can use our internal
        // EncodeUtil to decode all types. This util is also used on the server side, where (in the case of the
        // standalone server) we have no reference of SS or Unity internal types
        return val switch {
            Math.Vector2 v => (Vector2) v,
            Math.Vector3 v => (Vector3) v,
            Serialization.MapZone m => (MapZone) m,
            BossStatueCompletion c => (BossStatue.Completion) c,
            BossSequenceDoorCompletion c => (BossSequenceDoor.Completion) c,
            List<Math.Vector3> l => l.Select(v => (Vector3) v).ToList(),
            int i when name != null && typeof(PlayerData).GetField(name)?.FieldType is { IsEnum: true } t => Enum
                .ToObject(t, i),
            _ => val
        };
    }

    /// <summary>
    /// Get the current save data as a dictionary with mapped indices and encoded values. This returns the global save
    /// data if the <paramref name="server"/> boolean is set. Otherwise, it returns the player save data.
    /// </summary>
    /// <returns>A dictionary with mapped indices and byte-encoded values.</returns>
    public static Dictionary<ushort, byte[]> GetCurrentSaveData(bool server, bool itemSharing) {
        var pd = PlayerData.instance;

        var saveData = new Dictionary<ushort, byte[]>();

        void AddToSaveData<TCollection, TLookup>(
            IEnumerable<TCollection> enumerable,
            Func<TCollection, TLookup> keyFunc,
            object syncMapping,
            BiLookup<TLookup, ushort> indexMapping,
            Func<TCollection, object> valueFunc
        ) {
            foreach (var collectionValue in enumerable) {
                var key = keyFunc.Invoke(collectionValue);

                if (syncMapping is Dictionary<TLookup, bool> boolMapping) {
                    if (!boolMapping.TryGetValue(key, out var shouldSync) || !shouldSync) {
                        continue;
                    }

                    // Since all geo rocks are server data, we need to check whether we are actually trying to get
                    // server data or not and continue appropriately
                    if (!server) {
                        continue;
                    }
                } else if (syncMapping is Dictionary<TLookup, SaveDataMapping.VarProperties> syncPropMapping) {
                    if (!syncPropMapping.TryGetValue(key, out var varProps)) {
                        continue;
                    }

                    // Skip values that are not supposed to be synced, or ones that have the property that it is
                    // server data. Since we will not require the hosting player's save data on the server.
                    if (!varProps.Sync) {
                        continue;
                    }

                    // Check whether the sync type corresponds with the server parameter. If it is server data, but
                    // we are trying to get player data, we continue
                    var shared = SaveSyncRules.IsShared(
                        varProps.Kind,
                        varProps.SyncType == SaveDataMapping.SyncType.Server,
                        itemSharing
                    );
                    if (shared != server) {
                        continue;
                    }
                }

                if (!indexMapping.TryGetValue(key, out var index)) {
                    continue;
                }

                var value = valueFunc.Invoke(collectionValue);

                saveData.Add(index, EncodeSaveDataValue(key as string, value));
            }
        }

        AddToSaveData(
            // (0.7.1 hits) without the host's loadout: a first-time friend, who starts from the host's part, gets none
            typeof(PlayerData).GetFields().Where(field => field.Name != Loadout.FieldName),
            fieldInfo => fieldInfo.Name,
            SaveDataMapping.PlayerDataVarProperties,
            SaveDataMapping.PlayerDataIndices,
            // An item container is stored as its snapshot
            fieldInfo => ComplexFieldSpecs.All.ContainsKey(fieldInfo.Name)
                ? ProjectionOps.Encode(true, ProjectionOps.Snapshot(ComplexFieldReader.Read(fieldInfo.Name)))
                : fieldInfo.GetValue(pd)
        );

        if (server) {
            // World objects the host's game has saved (walls, levers, pickups, ...), as they travel
            void AddWorldObject(
                string sceneName,
                string id,
                Dictionary<PersistentItemKey, SaveDataMapping.VarProperties> varProperties,
                BiLookup<PersistentItemKey, ushort> indices,
                int value,
                bool semi
            ) {
                var key = new PersistentItemKey { Id = id, SceneName = sceneName };
                if (varProperties.TryGetValue(key, out var varProps) && varProps.Sync && indices.TryGetValue(key, out var index)) {
                    saveData[index] = SemiPersistence.Encode(value, semi && SemiPersistence.AsAlone());
                }
            }

            SceneData.instance.PersistentBools.Mutate(item => AddWorldObject(
                item.SceneName, item.ID, SaveDataMapping.PersistentBoolVarProperties,
                SaveDataMapping.PersistentBoolIndices, (byte) (item.Value ? 1 : 0), item.IsSemiPersistent
            ));
            SceneData.instance.PersistentInts.Mutate(item => AddWorldObject(
                item.SceneName, item.ID, SaveDataMapping.PersistentIntVarProperties,
                SaveDataMapping.PersistentIntIndices, item.Value, item.IsSemiPersistent
            ));
            // (0.7.3) the hits left of each geo rock: one broken while the host played alone stood whole for a friend
            SceneData.instance.geoRocks.Mutate(rock => {
                var key = new PersistentItemKey { Id = rock.ID, SceneName = rock.SceneName };
                if (SaveDataMapping.GeoRockBools.TryGetValue(key, out var sync) && sync) {
                    saveData[SaveDataMapping.GeoRockIndices[key]] = [(byte) rock.Value];
                }
            });
        }

        return saveData;
    }

    /// <summary>
    /// Get the hash code of the combined values in a list.
    /// </summary>
    /// <param name="list">The list to calculate the hash code for.</param>
    /// <returns>0 if the list is empty or null, otherwise a hash code matching the specific order of values in the list.
    /// </returns>
    private static int GetListHashCode<T>(List<T>? list) => ListHash.Of(list);

    /// <summary>
    /// Get a copy of the given object for compound objects in the PlayerData, such as string lists, integer lists,
    /// completion for boss sequences or boss doors, etc.
    /// </summary>
    /// <param name="value">The object value to get a copy from.</param>
    /// <returns>The copy of the given value.</returns>
    /// <exception cref="ArgumentException">Thrown when a copy cannot be made, due to the given value being of a
    /// non-compound or non-PlayerData type.</exception>
    private static object? GetCompoundCopy(object? value) {
        switch (value) {
            // Unset compound fields (e.g. on a fresh PlayerData) stay unset
            case null:
                return null;
            case List<string> stringListValue:
                return new List<string>(stringListValue);
            case List<int> intListValue:
                return new List<int>(intListValue);
            case List<Vector3> vecListValue:
                return new List<Vector3>(vecListValue);
            case BossSequenceDoor.Completion bsdComp:
                return new BossSequenceDoor.Completion {
                    canUnlock = bsdComp.canUnlock,
                    unlocked = bsdComp.unlocked,
                    completed = bsdComp.completed,
                    allBindings = bsdComp.allBindings,
                    noHits = bsdComp.noHits,
                    boundNail = bsdComp.boundNail,
                    boundShell = bsdComp.boundShell,
                    boundCharms = bsdComp.boundCharms,
                    boundSoul = bsdComp.boundSoul,
                    viewedBossSceneCompletions = bsdComp.viewedBossSceneCompletions == null
                        ? []
                        : [..bsdComp.viewedBossSceneCompletions]
                };
            case BossStatue.Completion bsComp:
                return new BossStatue.Completion {
                    hasBeenSeen = bsComp.hasBeenSeen,
                    isUnlocked = bsComp.isUnlocked,
                    completedTier1 = bsComp.completedTier1,
                    completedTier2 = bsComp.completedTier2,
                    completedTier3 = bsComp.completedTier3,
                    seenTier3Unlock = bsComp.seenTier3Unlock,
                    usingAltVersion = bsComp.usingAltVersion
                };
            case HashSet<string> hashSetStringValue:
                return new HashSet<string>(hashSetStringValue);
            default:
                throw new ArgumentException($"Cannot get copy of value with type: {value.GetType()}");
        }
    }
}
