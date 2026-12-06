using System;
using System.Collections.Generic;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.6 mini PC opt-204) The registry's pick for an object: the entry whose base name is the longest one inside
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
}
