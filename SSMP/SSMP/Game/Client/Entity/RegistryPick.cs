using System;
using System.Collections.Generic;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.6 test PC opt-204) The registry's pick for an object: the entry whose base name is the longest one inside
/// the object's name, of those that pass their filters (EntityRegistry.TryGetEntry). TryGetEntry read the object's name
/// from the game once per entry (265 native calls, each a new string, for every candidate of a room): 16 to 20 ms of
/// each Bone_18 and Bone_East_01 entry. The name is now read once per object, and an entry that can't be longer than
/// the best so far skips its FSM and parent filters. The pick is the same.
/// </summary>
internal static class RegistryPick {
    /// <summary>Whether TryGetEntry reads the object's name once (false: once per entry, as before).</summary>
    internal static bool ReadsNameOnce() => true;

    /// <summary>The entry with the longest base name in <paramref name="name"/> that passes, or null.</summary>
    internal static T? Longest<T>(string name, IEnumerable<T> entries, Func<T, string> baseNameOf, Func<T, bool> passes)
        where T : class {
        T? found = null;
        var longest = 0;
        foreach (var entry in entries) {
            var baseName = baseNameOf(entry);
            // an empty base name or one no longer than the best so far can't win: its filters are not read
            if (baseName.Length <= longest || !name.Contains(baseName)) continue;
            if (!passes(entry)) continue;
            longest = baseName.Length;
            found = entry;
        }

        return found;
    }

    /// <summary>A reason of WhyNotUnlisted: it goes with the enemy above it.</summary>
    internal const string Part = "part of an enemy";

    /// <summary>
    /// (coop, 0.7.4) Why a thing with a HealthManager that no entry names stays each game's own, or null: it is an enemy,
    /// shared by the general entry (EntityType.Unlisted). A game update's new enemy is one enemy for every player without
    /// a list. Each reason is a kind of thing in today's rooms (NOTES 4120).
    /// </summary>
    /// <param name="hp">Its health as its room loads: a hit since then changes no game's pick.</param>
    /// <param name="hasScript">Whether it carries an FSM of its own.</param>
    /// <param name="underEnemy">Whether a shared enemy is above it: it is that enemy's part, copied with it.</param>
    /// <param name="inCorpse">Whether it is, or is in, a corpse (a beaten boss's talk).</param>
    /// <param name="offList">Whether the list leaves its name out on purpose (a twin's switch, a scent pile).</param>
    /// <param name="talks">Whether it can be talked to (NPCControlBase): somebody, whose talk, call and spar each game's own
    /// script runs. Shakra in Greymoor_08_mapper came to her bell pole in the scene host's game only (NOTES 4130).</param>
    internal static string? WhyNotUnlisted(string name, string? parent, int hp, bool hasScript, bool underEnemy, bool inCorpse,
        bool offList = false, bool talks = false) =>
        underEnemy ? Part :
        offList ? "off the list on purpose" :
        inCorpse ? "in a corpse" :
        talks ? "somebody to talk to" :
        hp <= 0 ? "no health" :
        !hasScript ? "no script" :
        // the pad under a player bites that player, in their own game; shared, only the scene host's pads would bite
        name == "Enemy" && parent?.StartsWith("Lilypad Plat", StringComparison.Ordinal) == true ? "a lily pad's bite" :
        null;
}
