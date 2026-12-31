using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using SSMP.Game.Client.Entity.Component;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// Loads and provides read-only access to entity registry data at startup.
/// Matches game objects to their registered <see cref="EntityRegistryEntry"/> by name, FSM, and parent.
/// Thread-safe for concurrent reads after initialization.
/// </summary>
internal static class EntityRegistry {
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool RegistersTrapBodies() => true;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool RegistersMiteflySprite() => true;

    /// <summary>(coop, 0.4 enemies) The Flower Queen's spike balls as an entity kind (FlowerQueenSpike): each game
    /// threw its own, with random waits, offsets and rotation (NOTES 601). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersFlowerSpikes() => true;

    /// <summary>(coop, 0.5 enemies B) Grand Mother Silk's finger blades as an entity kind (SilkFingerBlade): each game
    /// ran its own hands and blades, with a random swipe side, targets and waits (NOTES 822). Not inlined: the twin
    /// skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersSilkBlades() => true;

    /// <summary>(coop, 0.5 enemies B) The First Sinner's pin projectiles as an entity kind (FirstSinnerPin): each game
    /// picked its own pins, places and angles (NOTES 823). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersSinnerPins() => true;

    /// <summary>(coop, 0.5.1 enemies B) The Unravelled's spears as an entity kind (WardBossSpear): each game ran its own
    /// spears, aimed at its own hero or a random x (NOTES 962). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersWardSpears() => true;

    /// <summary>(coop, 0.6 enemies A) The Black Thread Cores (Black_Thread_Core and its _Citadel form, with their Abyss
    /// Shot Attack) as an entity kind (BlackThreadCore): each game ran its own core, its whips and shots aimed at its own
    /// hero, its own health, and the host's kill left the friend's out (NOTES 1077). Not inlined: the twin skips it (false).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersThreadCores() => true;

    /// <summary>(coop, 0.6 enemies A) The Wisp Flame Lanterns (Wisp_02, Wisp_07, Wisp_08) as an entity kind
    /// (WispFlameLantern): each game ran its own lantern, its fireball diving at its own hero (NOTES 1233; see
    /// LanternAims). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersWispLanterns() => true;

    /// <summary>(coop, 0.7.3) The Bay's pirates as entity kinds (BayPirateHulk to BayPirateBomber): each game ran its own,
    /// each at its own hero, and a wave the host won left the friend's standing (NOTES 3540). Not inlined: a --skip of it
    /// gives false, which also makes a wave of enemies no entry names.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersPirates() => true;

    /// <summary>(coop, 0.7.3) The Blue Angel (Bay_Cave_10) and her healing bubble as entity kinds (BlueAngel,
    /// BlueAngelBubble): each game ran its own boss (NOTES 3540). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersBlueAngel() => true;

    /// <summary>(coop, 0.7.3) The Blue Whale (Bay_Island_Basement) and what drops her boulders as entity kinds
    /// (BlueWhale, BlueWhaleBoulders): each game ran its own. Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersBlueWhale() => true;

    /// <summary>(coop, 0.7.3) The Huge Gull (Bay_Island_Pillars, Bay_Island_Tavern), her summoner and the gulls it calls as
    /// entity kinds: each game ran its own (NOTES 3544). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersHugeGull() => true;

    /// <summary>(coop, 0.7.3) The kelp crew's hulk (Bay_Cave_11) and what spawns his jelly eggs as entity kinds: each game
    /// ran its own (NOTES 3544). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersKelpHulk() => true;

    /// <summary>(coop, 0.7.3) The Pirate Captain, at the town (Bay_01) and in his last fight (Bay_Treasure_Island), and what
    /// drops the flares of that fight as entity kinds: each game ran its own (NOTES 3540). Not inlined: the twin skips it
    /// (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersPirateBoss() => true;

    /// <summary>(coop, 0.5.1 enemies A) The Surgeon's Attack Threads as a child entity: their own Threads FSM starts on
    /// the parent's Attack event, which a copy never sends, so the friend's threads hit unseen and unheard (NOTES 942).
    /// Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersSurgeonThreads() => true;

    /// <summary>(coop, 0.7.1 hits) The Cogwork and Clover Dancers' Clashers as child entities: each copy's own Do Clash
    /// FSM ran where the copies touched, so the clash's clink, flash and shake came in one game alone (NOTES 2839).
    /// Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersDancerClash() => true;

    /// <summary>(coop, 0.7.1 looks) The Father of the Flame's four Brazier Arms as child entities: their own FSM is lit by
    /// an event his Intro registers, which a copy never sends, so they stayed dark in the other game, unhit and unbroken
    /// (NOTES 3178). Not inlined: the twin skips it (false).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool RegistersFatherArms() => true;

    /// <summary>
    /// (coop, 0.4) The Mite Trap's own entry, which carries its children's active states (ChildrenActivation): a sprung
    /// trap lies on its child Phys, which only the runner's game switched on, so taken over it came out kinematic with
    /// Phys off and a hit sent it through the ceiling (probe_trap_takeover_hit). Not inlined: takeover_rooms' twin skips
    /// it, which gives false, and the trap is a plain Mite again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool CarriesTrapChildren() => true;

    /// <summary>
    /// The file path of the embedded resource file for the entity registry.
    /// </summary>
    private const string EntityRegistryFilePath = "SSMP.Resource.entity-registry.json";

    /// <summary>
    /// List of all entity registry entries that are loaded from the embedded file.
    /// Read-only after static constructor completes. Concurrent reads are safe.
    /// </summary>
    private static readonly List<EntityRegistryEntry> Entries;

    static EntityRegistry() {
        var loadedEntries = FileUtil.LoadObjectFromEmbeddedJson<List<EntityRegistryEntry>>(EntityRegistryFilePath)
                            ?? throw new InvalidDataException("Could not deserialize entries from embedded JSON.");

        Entries = GetValidEntries(loadedEntries);
    }

    /// <summary>
    /// Filters out entries whose <see cref="EntityRegistryEntry.TypeName"/> has no mapping in
    /// <see cref="EntityType"/>, and recursively validates children.
    /// </summary>
    /// <param name="entries">The raw loaded entries.</param>
    /// <returns>A validated list of entries.</returns>
    private static List<EntityRegistryEntry> GetValidEntries(IEnumerable<EntityRegistryEntry> entries) {
        var validEntries = new List<EntityRegistryEntry>();

        foreach (var entry in entries) {
            if (!entry.HasValidType) {
                Logger.Warn(
                    $"Ignoring entity registry entry '{entry.BaseObjectName}' with unmapped type '{entry.TypeName}'"
                );
                continue;
            }

            if (entry.Children != null) {
                entry.Children = GetValidEntries(entry.Children);
            }

            validEntries.Add(entry);
        }

        return validEntries;
    }

    /// <summary>
    /// Finds the best-matching entry for <paramref name="gameObject"/> within the top-level registry.
    /// Matching prefers the entry with the longest <see cref="EntityRegistryEntry.BaseObjectName"/>
    /// that is a substring of the object's name, optionally filtered by FSM and parent name.
    /// </summary>
    /// <param name="gameObject">The game object to find an entry for.</param>
    /// <param name="foundEntry">The matched entry, or <c>null</c> if none matched.</param>
    /// <returns><c>true</c> if a matching entry was found.</returns>
    public static bool TryGetEntry(GameObject gameObject, [NotNullWhen(true)] out EntityRegistryEntry? foundEntry) {
        // (coop, 0.7.4) one that took the general entry is an enemy to every other asker too, and so is its copy
        if (!TryGetEntry(Entries, gameObject, out foundEntry) &&
            Unlisted.TryGetValue(Entity.OriginalOf(gameObject) ?? gameObject, out _)) foundEntry = General;
        return foundEntry != null;
    }

    /// <summary>
    /// Finds the best-matching entry for <paramref name="gameObject"/> within
    /// <paramref name="entries"/>. Useful for searching within a parent entry's children.
    /// </summary>
    /// <remarks>
    /// Known limitation: entries that share the same <see cref="EntityRegistryEntry.BaseObjectName"/>
    /// and FSM names are ambiguous. The type field is not part of the selection criteria.
    /// Example: GreatConchfly vs RagingConchfly under Coral Conch Driller Giant Solo.
    /// </remarks>
    /// <param name="entries">The set of entries to search.</param>
    /// <param name="gameObject">The game object to find an entry for.</param>
    /// <param name="foundEntry">The matched entry, or <c>null</c> if none matched.</param>
    /// <returns><c>true</c> if a matching entry was found.</returns>
    public static bool TryGetEntry(
        IEnumerable<EntityRegistryEntry> entries,
        GameObject gameObject,
        [NotNullWhen(true)] out EntityRegistryEntry? foundEntry
    ) {
        foundEntry = null;
        if (RegistryPick.ReadsNameOnce()) return TryGetEntryNamedOnce(entries, gameObject, out foundEntry);

        // (coop) the Rock Rollers wish's scent piles are no enemy, though their names and FSMs match its entry
        if (ScentPiles.Excludes() && ScentPiles.IsPile(gameObject.name)) return false;
        if (FarCalls.Excludes() && FarCalls.IsCaller(gameObject.name)) return false;
        if (SleepingKnight.Excludes() && SleepingKnight.IsHer(gameObject.name)) return false;
        var longestBaseName = 0;

        // GetComponents<T>() allocates a new array each call. We defer it until we encounter
        // an entry that actually requires FSM filtering, and then reuse the result for the rest
        // of the loop. This avoids the allocation entirely when no entry uses FSM names.
        PlayMakerFSM[]? fsms = null;

        foreach (var entry in entries) {
            if (Skipped(entry)) continue;
            if (!gameObject.name.Contains(entry.BaseObjectName)) {
                continue;
            }

            if (entry.HasFsmFilter) {
                fsms ??= gameObject.GetComponents<PlayMakerFSM>();
                if (!HasMatchingFsm(fsms, entry)) continue;
            }

            if (entry.ParentName != null) {
                var parent = gameObject.transform.parent;
                // No parent means it trivially cannot match the required parent name.
                if (!parent || !parent.gameObject.name.Contains(entry.ParentName)) {
                    continue;
                }
            }

            var nameLength = entry.BaseObjectName.Length;
            if (nameLength <= longestBaseName) {
                continue;
            }

            longestBaseName = nameLength;
            foundEntry = entry;
        }

        // Do not use (longestBaseName == 0) as the "not found" check: an entry with an empty
        // BaseObjectName would always match Contains("") but would never win the length comparison,
        // causing a false negative. foundEntry != null is strictly correct.
        return foundEntry != null;
    }

    /// <summary>
    /// (coop, 0.6 test PC opt-204) TryGetEntry with the object's name read once, and its parent's name once, instead
    /// of once per entry (<see cref="RegistryPick"/>). The same pick: the longest base name that passes its filters.
    /// </summary>
    private static bool TryGetEntryNamedOnce(
        IEnumerable<EntityRegistryEntry> entries,
        GameObject gameObject,
        [NotNullWhen(true)] out EntityRegistryEntry? foundEntry
    ) {
        foundEntry = null;
        var name = gameObject.name;
        // (coop) the Rock Rollers wish's scent piles are no enemy, though their names and FSMs match its entry
        if (ScentPiles.Excludes() && ScentPiles.IsPile(name)) return false;
        if (FarCalls.Excludes() && FarCalls.IsCaller(name)) return false; // nor are the Muckmen's calls in the distance
        if (SleepingKnight.Excludes() && SleepingKnight.IsHer(name)) return false; // nor she who waits for a heart

        PlayMakerFSM[]? fsms = null;
        string? parentName = null;
        var parentRead = false;
        foundEntry = RegistryPick.Longest(name, entries, entry => entry.BaseObjectName, entry => {
            if (Skipped(entry)) return false;
            if (entry.HasFsmFilter) {
                fsms ??= gameObject.GetComponents<PlayMakerFSM>();
                if (!HasMatchingFsm(fsms, entry)) return false;
            }

            if (entry.ParentName == null) return true;
            if (!parentRead) {
                var parent = gameObject.transform.parent;
                // No parent means it trivially cannot match the required parent name.
                parentName = parent ? parent.gameObject.name : null;
                parentRead = true;
            }

            return parentName != null && parentName.Contains(entry.ParentName);
        });
        return foundEntry != null;
    }

    /// <summary>(coop, 0.7.4) The entry an enemy without one gets: what 286 of the list's 299 hold (NOTES 4124).</summary>
    private static readonly EntityRegistryEntry General =
        JsonConvert.DeserializeObject<EntityRegistryEntry>("{\"type\":\"Unlisted\",\"components\":[\"Rotation\"]}")!;

    /// <summary>(coop, 0.7.4) The originals that took it.</summary>
    private static readonly ConditionalWeakTable<GameObject, EntityRegistryEntry> Unlisted = new();

    /// <summary>(coop, 0.7.4) The switch of the general entry. Not inlined: a --skip of it gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SharesUnlisted() => true;

    /// <summary>(coop, 0.7.4) The general entry for an object of the room that no entry names and that is an enemy.</summary>
    internal static bool TryGetUnlisted(GameObject gameObject, [NotNullWhen(true)] out EntityRegistryEntry? entry) {
        entry = SharesUnlisted() && WhyNotUnlisted(gameObject) == null ? General : null;
        if (entry == null) return false;
        Unlisted.GetValue(gameObject, _ => General);
        Logger.Info($"(coop) on the general entry: {gameObject.scene.name} '{gameObject.name}'");
        return true;
    }

    /// <summary>
    /// (coop, 0.7.4) Whether this name was taken off the list on purpose: by one of the switches above (a twin's), or as no
    /// enemy. The general entry would share it after all.
    /// </summary>
    private static bool OffList(string name) => ScentPiles.IsPile(name) || FarCalls.IsCaller(name) || SleepingKnight.IsHer(name) ||
        Entries.Any(entry => Skipped(entry) && name.Contains(entry.BaseObjectName));

    /// <summary>
    /// (coop, 0.7.4) Why an object no entry names is no shared enemy, or null: it is one (RegistryPick.WhyNotUnlisted).
    /// </summary>
    internal static string? WhyNotUnlisted(GameObject gameObject) {
        if (!gameObject.TryGetComponent<HealthManager>(out var health)) return "no health";
        bool underEnemy = false, inCorpse = IsCorpse(gameObject);
        for (var up = gameObject.transform.parent; up != null; up = up.parent) {
            inCorpse |= IsCorpse(up.gameObject);
            underEnemy |= TryGetEntry(up.gameObject, out _) || WhyNotUnlisted(up.gameObject) == null;
        }

        var parent = gameObject.transform.parent;
        return RegistryPick.WhyNotUnlisted(gameObject.name, parent ? parent.name : null, health.hp,
            gameObject.GetComponent<PlayMakerFSM>() != null, underEnemy, inCorpse, OffList(gameObject.name),
            gameObject.GetComponent<NPCControlBase>() != null);

        static bool IsCorpse(GameObject o) => o.name.StartsWith("corpse", StringComparison.OrdinalIgnoreCase) ||
            o.GetComponent<Corpse>() != null || o.GetComponent<ActiveCorpse>() != null || o.GetComponent<CorpseItems>() != null;
    }

    /// <summary>Whether this entry is switched off (its type's switch above).</summary>
    private static bool Skipped(EntityRegistryEntry entry) {
        if ((entry.Type is EntityType.MossBoneCocoon or EntityType.ShellwoodHive) && !RegistersTrapBodies()) return true;
        if (entry.Type == EntityType.Fluttermite && entry.BaseObjectName == "Sprite" &&
            entry.ParentName == "Mitefly" && !RegistersMiteflySprite()) return true;
        if (entry.BaseObjectName == "Mite Trap" && !CarriesTrapChildren()) return true;
        if (entry.Type == EntityType.FlowerQueenSpike && !RegistersFlowerSpikes()) return true;
        if (entry.Type == EntityType.SilkFingerBlade && !RegistersSilkBlades()) return true;
        if (entry.Type == EntityType.FirstSinnerPin && !RegistersSinnerPins()) return true;
        if (entry.Type == EntityType.WardBossSpear && !RegistersWardSpears()) return true;
        if (entry.Type == EntityType.BlackThreadCore && !RegistersThreadCores()) return true;
        if (entry.Type == EntityType.WispFlameLantern && !RegistersWispLanterns()) return true;
        if (entry.Type is >= EntityType.BayPirateHulk and <= EntityType.BayPirateBomber && !RegistersPirates()) return true;
        if (entry.Type is EntityType.BlueAngel or EntityType.BlueAngelBubble && !RegistersBlueAngel()) return true;
        if (entry.Type is EntityType.BlueWhale or EntityType.BlueWhaleBoulders && !RegistersBlueWhale()) return true;
        if (entry.Type is EntityType.BayGullHuge or EntityType.BayGullSummoner or EntityType.BayGullSummoned &&
            !RegistersHugeGull()) return true;
        if (entry.Type is EntityType.BayPirateHulkKelp or EntityType.BayPirateHulkEggs && !RegistersKelpHulk()) return true;
        if (entry.Type is EntityType.BayPirateBoss or EntityType.BayFlareDropper && !RegistersPirateBoss()) return true;
        if (entry.Type == EntityType.Surgeon && entry.ParentName != null && !RegistersSurgeonThreads()) return true;
        if (entry.Type == EntityType.CogworkDancers && entry.ParentName != null && !RegistersDancerClash()) return true;
        if (entry.Type == EntityType.FatherOfTheFlame && entry.ParentName != null && !RegistersFatherArms()) return true;
        return false;
    }

    /// <summary>
    /// Returns true if any FSM in <paramref name="fsms"/> matches the entry's FSM name filter.
    /// Avoids LINQ and closure allocations; uses the entry's pre-built hash set for O(1) lookup.
    /// </summary>
    /// <param name="fsms">The FSMs on the game object.</param>
    /// <param name="entry">The registry entry with filter filters.</param>
    /// <returns>True if a match exists, false otherwise.</returns>
    private static bool HasMatchingFsm(PlayMakerFSM[] fsms, EntityRegistryEntry entry) {
        foreach (var fsm in fsms) {
            if (entry.ContainsFsmName(fsm.Fsm.Name)) return true;
        }

        return false;
    }
}

/// <summary>
/// A single entry in the entity registry, describing how to identify and construct an entity.
/// Instances are created by JSON deserialization and treated as read-only after initialization.
/// </summary>
internal class EntityRegistryEntry {
    /// <summary>
    /// The base of the game object name for this entity type.
    /// For example: "Zombie Leaper", which in-game may appear as "Zombie Leaper (Clone) (1)".
    /// Matching uses <see cref="string.Contains(string)"/> against the live object's name.
    /// </summary>
    [JsonProperty("base_object_name")]
    public string BaseObjectName { get; set; } = null!;

    /// <summary>The resolved entity type. Valid only when <see cref="HasValidType"/> is true.</summary>
    [JsonIgnore]
    public EntityType Type { get; private set; }

    /// <summary>The raw type string from the registry file, used for diagnostics and logging.</summary>
    [JsonProperty("type")]
    public string TypeName { get; private set; } = null!;

    /// <summary>
    /// Whether <see cref="TypeName"/> successfully mapped to a known <see cref="EntityType"/>.
    /// Entries where this is false are discarded during loading.
    /// </summary>
    [JsonIgnore]
    public bool HasValidType { get; private set; }

    /// <summary>
    /// FSM names used to disambiguate this entry from others sharing the same
    /// <see cref="BaseObjectName"/>. Null or empty means FSM matching is not required.
    /// </summary>
    [JsonProperty("fsm_names")]
    public List<string>? FsmNames { get; set; }

    /// <summary>
    /// Required parent name substring, or null if the parent is not part of the match criteria.
    /// </summary>
    [JsonProperty("parent_name")]
    public string? ParentName { get; set; }

    /// <summary>
    /// Additional component types to initialize when this entity is created.
    /// </summary>
    [JsonProperty("components")]
    public EntityComponentType[]? ComponentTypes { get; set; }

    /// <summary>
    /// Alert range name fragments that identify ranges which may validate an existing approved target,
    /// but must not acquire or switch to a new target.
    /// </summary>
    [JsonProperty("non_acquiring_ranges")]
    public List<string>? NonAcquiringRanges { get; set; }

    /// <summary>
    /// Child entries nested under this entry. Populated from the registry file and validated
    /// during startup. Null if no children are defined.
    /// </summary>
    [JsonProperty("children")]
    public List<EntityRegistryEntry>? Children { get; set; }

    /// <summary>
    /// True if this entry requires FSM-based filtering during lookup.
    /// Set during deserialization; safe to read concurrently.
    /// </summary>
    [JsonIgnore]
    internal bool HasFsmFilter { get; private set; }

    /// <summary>
    /// Fast-lookup set compiled from FsmNames for O(1) comparison checks.
    /// </summary>
    private HashSet<string>? _fsmNameSet;

    [OnDeserialized]
    private void OnDeserialized(StreamingContext _) {
        HasValidType = Enum.TryParse(TypeName, ignoreCase: false, out EntityType type);
        Type = type;

        if (FsmNames is not { Count: > 0 }) return;
        _fsmNameSet = new HashSet<string>(FsmNames, StringComparer.Ordinal);
        HasFsmFilter = true;
    }

    /// <summary>
    /// Returns true if <paramref name="fsmName"/> is in this entry's FSM name filter.
    /// Always false when <see cref="HasFsmFilter"/> is false.
    /// </summary>
    internal bool ContainsFsmName(string fsmName) => _fsmNameSet?.Contains(fsmName) ?? false;
}
