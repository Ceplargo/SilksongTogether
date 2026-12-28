using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using SSMP.Collection;
using SSMP.Logging;
using SSMP.Util;
// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
// ReSharper disable UnusedAutoPropertyAccessor.Global
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

namespace SSMP.Game.Client.Save; 

/// <summary>
/// Serializable data class that stores mappings for what scene data should be synchronised and their indices used for networking.
/// </summary>
internal class SaveDataMapping {
    /// <summary>
    /// The file path of the embedded resource file for save data.
    /// </summary>
    private const string SaveDataFilePath = "SSMP.Resource.save-data.json";
    
    /// <summary>
    /// The static instance of the mapping.
    /// </summary>
    [JsonIgnore]
    private static SaveDataMapping _instance;
    
    /// <inheritdoc cref="_instance"/>
    [JsonIgnore]
    public static SaveDataMapping Instance {
        get {
            if (_instance == null) {
                var loadedInstance = FileUtil.LoadObjectFromEmbeddedJson<SaveDataMapping>(SaveDataFilePath);

                _instance = loadedInstance ?? throw new InvalidDataException("Could not load save data mapping from embedded JSON");
                _instance.Initialize();
            }

            return _instance;
        }
    }

    /// <summary>
    /// Dictionary mapping player data variable names to variable properties (containing for example whether they
    /// should be synchronised).
    /// </summary>
    [JsonProperty("playerData")]
    public Dictionary<string?, VarProperties> PlayerDataVarProperties { get; private set; }
    
    /// <summary>
    /// Bi-directional lookup that maps save data names and their indices.
    /// </summary>
    [JsonIgnore]
    public BiLookup<string?, ushort> PlayerDataIndices { get; private set; }

    /// <summary>
    /// Deserialized key-value pairs for the geo rock data in the JSON.
    /// </summary>
#pragma warning disable 0649
    [JsonProperty("geoRocks")]
    private readonly List<KeyValuePair<PersistentItemKey, bool>> _geoRockDataValues;
#pragma warning restore 0649
    
    /// <summary>
    /// Dictionary mapping geo rock item keys to booleans indicating whether they should be synchronised.
    /// </summary>
    [JsonIgnore]
    public Dictionary<PersistentItemKey, bool> GeoRockBools { get; private set; }

    /// <summary>
    /// Bi-directional lookup that maps geo rock names and their indices.
    /// </summary>
    [JsonIgnore]
    public BiLookup<PersistentItemKey, ushort> GeoRockIndices { get; private set; }
    
    /// <summary>
    /// Deserialized key-value pairs for the persistent bool data in the JSON.
    /// </summary>
#pragma warning disable 0649
    [JsonProperty("persistentBoolItems")]
    private readonly List<KeyValuePair<PersistentItemKey, VarProperties>> _persistentBoolsDataValues;
#pragma warning restore 0649
    
    /// <summary>
    /// Dictionary mapping persistent bool item keys to variable properties (containing for example whether they
    /// should be synchronised).
    /// </summary>
    [JsonIgnore]
    public Dictionary<PersistentItemKey, VarProperties> PersistentBoolVarProperties { get; private set; }

    /// <summary>
    /// Bi-directional lookup that maps persistent bool item keys and their indices.
    /// </summary>
    [JsonIgnore]
    public BiLookup<PersistentItemKey, ushort> PersistentBoolIndices { get; private set; }
    
    /// <summary>
    /// Deserialized key-value pairs for the persistent int data in the JSON.
    /// </summary>
#pragma warning disable 0649
    [JsonProperty("persistentIntItems")]
    private readonly List<KeyValuePair<PersistentItemKey, VarProperties>> _persistentIntDataValues;
#pragma warning restore 0649
    
    /// <summary>
    /// Dictionary mapping persistent int item keys to variable properties (containing for example whether they
    /// should be synchronised).
    /// </summary>
    [JsonIgnore]
    public Dictionary<PersistentItemKey, VarProperties> PersistentIntVarProperties { get; private set; }

    /// <summary>
    /// Bi-directional lookup that maps persistent int item keys and their indices.
    /// </summary>
    [JsonIgnore]
    public BiLookup<PersistentItemKey, ushort> PersistentIntIndices { get; private set; }

    /// <summary>
    /// (coop, 0.6) Deserialized keys of each enemy's Black Thread roll (<see cref="ThreadedRolls"/>): synced semi-persistent
    /// scene bools, numbered after the scene ints so every earlier key keeps its number.
    /// </summary>
#pragma warning disable 0649
    [JsonProperty("blackThreadRolls")]
    private readonly List<PersistentItemKey> _blackThreadRolls;
#pragma warning restore 0649

    /// <summary>
    /// (coop, 0.6) Deserialized scene bools listed after 0.5.1, numbered last so every released key keeps its number.
    /// </summary>
#pragma warning disable 0649
    [JsonProperty("laterBoolItems")]
    private readonly List<KeyValuePair<PersistentItemKey, VarProperties>> _laterBoolsDataValues;
#pragma warning restore 0649

    /// <summary>(coop, 0.6) Deserialized scene ints listed after 0.5.1, numbered after the later bools.</summary>
#pragma warning disable 0649
    [JsonProperty("laterIntItems")]
    private readonly List<KeyValuePair<PersistentItemKey, VarProperties>> _laterIntsDataValues;
#pragma warning restore 0649

    /// <summary>
    /// (coop, 0.7.3) Deserialized keys of the Black Thread rolls listed after 0.7.2 (the Sea of Sorrow's), numbered last.
    /// </summary>
#pragma warning disable 0649
    [JsonProperty("laterBlackThreadRolls")]
    private readonly List<PersistentItemKey> _laterBlackThreadRolls;
#pragma warning restore 0649

    /// <summary>(coop, 0.6) The Black Thread roll keys, also in the persistent bool lookups.</summary>
    [JsonIgnore]
    public HashSet<PersistentItemKey> BlackThreadRolls { get; private set; }

    /// <summary>
    /// Deserialized list of strings that represent variable names with the type of a string list.
    /// </summary>
    [JsonProperty("stringListVariables")]
    public readonly List<string?> StringListVariables;

    /// <summary>
    /// Deserialized list of strings that represent variable names with the type of BossSequenceDoor.Completion.
    /// </summary>
    [JsonProperty("bossSequenceDoorCompletionVariables")]
    public readonly List<string?> BossSequenceDoorCompletionVariables;
    
    /// <summary>
    /// Deserialized list of strings that represent variable names with the type of BossStatue.Completion.
    /// </summary>
    [JsonProperty("bossStatueCompletionVariables")]
    public readonly List<string?> BossStatueCompletionVariables;

    /// <summary>
    /// Deserialized list of strings that represent variable names with the type of a vector3 list.
    /// </summary>
    [JsonProperty("vectorListVariables")]
    public readonly List<string?> VectorListVariables;
    
    /// <summary>
    /// Deserialized list of strings that represent variable names with the type of integer list.
    /// </summary>
    [JsonProperty("intListVariables")]
    public readonly List<string?> IntListVariables;

    /// <summary>
    /// Initializes the class by converting the deserialized data fields into the various dictionaries and lookups.
    /// </summary>
    public void Initialize() {
        if (PlayerDataVarProperties == null) {
            Logger.Warn("Player data bools for save data is null");
            return;
        }

        if (_geoRockDataValues == null) {
            Logger.Warn("Geo rock data values for save data is null");
            return;
        }
        
        if (_persistentBoolsDataValues == null) {
            Logger.Warn("Persistent bools data values for save data is null");
            return;
        }
        
        if (_persistentIntDataValues == null) {
            Logger.Warn("Persistent int data values for save data is null");
            return;
        }
        
        PlayerDataIndices = new BiLookup<string?, ushort>();
        ushort index = 0;
        foreach (var playerDataBool in PlayerDataVarProperties.Where(kv => !kv.Value.AfterRelease072)) {
            PlayerDataIndices.Add(playerDataBool.Key, index++);
        }

        GeoRockBools = _geoRockDataValues.ToDictionary(kv => kv.Key, kv => kv.Value);
        GeoRockIndices = new BiLookup<PersistentItemKey, ushort>();
        foreach (var geoRockData in GeoRockBools.Keys) {
            GeoRockIndices.Add(geoRockData, index++);
        }

        PersistentBoolVarProperties = _persistentBoolsDataValues.ToDictionary(kv => kv.Key, kv => kv.Value);
        PersistentBoolIndices = new BiLookup<PersistentItemKey, ushort>();
        foreach (var persistentBoolData in PersistentBoolVarProperties.Keys) {
            PersistentBoolIndices.Add(persistentBoolData, index++);
        }

        PersistentIntVarProperties = _persistentIntDataValues.ToDictionary(kv => kv.Key, kv => kv.Value);
        PersistentIntIndices = new BiLookup<PersistentItemKey, ushort>();
        foreach (var persistentIntData in PersistentIntVarProperties.Keys) {
            PersistentIntIndices.Add(persistentIntData, index++);
        }

        // (coop, 0.6) after the scene ints: a 0.5.1 save's and server's numbers keep their meaning
        BlackThreadRolls = new HashSet<PersistentItemKey>();
        AddRolls(_blackThreadRolls);
        // (coop, 0.6) scene bools, then ints, listed after 0.5.1: numbered last, as the rolls
        AddLater(false);

        // (coop, 0.7.3) the keys listed after 0.7.2, every kind of them, numbered after all of 0.7.2's
        foreach (var playerDataBool in PlayerDataVarProperties.Where(kv => kv.Value.AfterRelease072)) {
            PlayerDataIndices.Add(playerDataBool.Key, index++);
        }

        AddLater(true);
        AddRolls(_laterBlackThreadRolls);

        void AddRolls(List<PersistentItemKey>? rolls) {
            foreach (var roll in rolls ?? []) {
                if (PersistentBoolIndices.ContainsFirst(roll)) continue;
                PersistentBoolVarProperties[roll] = new VarProperties {
                    Sync = true, SyncType = SyncType.Server, IgnoreSceneHost = false, VarType = "System.Boolean"
                };
                PersistentBoolIndices.Add(roll, index++);
                BlackThreadRolls.Add(roll);
            }
        }

        void AddLater(bool after072) {
            foreach (var later in (_laterBoolsDataValues ?? []).Where(kv => kv.Value.AfterRelease072 == after072)) {
                PersistentBoolVarProperties[later.Key] = later.Value;
                PersistentBoolIndices.Add(later.Key, index++);
            }

            foreach (var later in (_laterIntsDataValues ?? []).Where(kv => kv.Value.AfterRelease072 == after072)) {
                PersistentIntVarProperties[later.Key] = later.Value;
                PersistentIntIndices.Add(later.Key, index++);
            }
        }

        // Process special "InitialValue" values in the PlayerData variable properties
        // These values can only be string lists or integers, but are read by the JSON deserializer, which means that
        // they'll be of type JArray or Int64 (long), so we convert them to their proper values
        foreach (var varProps in PlayerDataVarProperties.Values) {
            var initialValue = varProps.InitialValue;
            if (initialValue is JArray jArray) {
                varProps.InitialValue = jArray.ToObject<List<string>>();
            } else if (initialValue is long longValue) {
                varProps.InitialValue = (int) longValue;
            }
        }
    }

    /// <summary>
    /// Properties for save data variables that denote things like whether to synchronise the values.
    /// </summary>
    internal class VarProperties {
        /// <summary>
        /// Whether to sync this value. If true, the variable <seealso cref="SyncType"/> indicates where to store
        /// the synced values.
        /// </summary>
        public bool Sync { get; set; }
        /// <summary>
        /// The sync type of this value. Type Player is used for player specific values and Server is used for
        /// global world specific values.
        /// </summary>
        public SyncType SyncType { get; set; }
        /// <summary>
        /// Whether to ignore the check for scene host when sending/processing a save data for this value.
        /// </summary>
        public bool IgnoreSceneHost { get; set; }
        /// <summary>
        /// The type of the variable that holds this value.
        /// </summary>
        public string VarType { get; set; }
        /// <summary>
        /// Whether the value for this variable should be handled additively, i.e. by networking the delta of the
        /// value instead of the actual value. This is used for variables that can be modified by multiple players
        /// at once and thus can have incorrect values due to networking race conditions.
        /// </summary>
        public bool Additive { get; set; }
        /// <summary>
        /// The initial value of the variable if it is not the default for the type. Otherwise, it will be null.
        /// </summary>
        public object? InitialValue { get; set; }
        /// <summary>
        /// How this value is shared between players. Null for values without a kind, which follow
        /// <see cref="SyncType"/>.
        /// </summary>
        public SaveKind? Kind { get; set; }
        /// <summary>
        /// (coop, 0.7.3) Whether the value was listed after 0.7.2: it is numbered after every key 0.7.2 has, so an older
        /// game or server still means the same value by each number.
        /// </summary>
        public bool AfterRelease072 { get; set; }
    }

    /// <summary>
    /// The sync type for sync properties indicating whether values are global or player specific.
    /// </summary>
    [JsonConverter(typeof(StringEnumConverter))]
    internal enum SyncType {
        Player,
        Server
    }
}
