using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.1) The name a room's stable scene ids are hashed from. An id has 16 bits, and in the rooms listed here two
/// enemies' places gave the same one: the second was never registered, so each game ran its own. Such a room is hashed
/// under its name with a suffix, the same in every game whatever order the enemies load in. A new one shows as "Stable
/// entity ID collision" in the log, and fails the sweeps' rows (tools/entity_ids.py).
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class SceneKeys {
    internal static readonly Dictionary<string, string> Suffixes = new() {
        // two waves' Coral Hunter and Coral Conch Driller (1), of 161 enemies (@2 gave two other pairs one id)
        ["Memory_Coral_Tower"] = "@3"
    };

    /// <summary>The key to hash this room's ids from.</summary>
    public static string Of(string scene) =>
        Suffixes.TryGetValue(scene, out var suffix) && KeepsIdsApart() ? scene + suffix : scene;

    /// <summary>The coral_ids check's twin skips it: every room is hashed under its own name.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsIdsApart() => true;
}
