using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.3) The bay's lightning, cannonballs and passing islands, and the fishing game's weather and island: each game drew its own
/// at random. The scene host's game draws for the room. The rules here; the game side in <see cref="SkyFollow"/>.
/// </summary>
internal static class SkyPicks {
    public const string Prefix = "Sky:";
    public const string Ask = "ask";

    /// <summary>The fishing game's sets, one child of each on, drawn as the room loads (ActivateRandomChild).</summary>
    public static readonly string[] Sets = ["Catching Game weather sets", "Catching Game island sets"];
    public const string SetsRoom = "Bay_Open_Sea";

    /// <summary>Whether an ActivateRandomChildrenTimer is followed: the bay's sky, not a boss's death or the ink on the
    /// player's own screen.</summary>
    public static bool Follows(string scene, string timer) => scene.StartsWith("Bay_", StringComparison.Ordinal)
        && (timer == "cannonballs" || timer == "initial set" || new[] { "lightning", "bolt activator", "bolt_activator" }.Any(timer.Contains));

    /// <summary>The word for the children (their places) a timer or a set just turned on.</summary>
    public static string Word(string path, IEnumerable<int> on) => $"{path}|{string.Join(",", on)}";

    public static (string Path, int[] On)? Parse(string word) {
        var bar = word.LastIndexOf('|');
        if (bar <= 0) return null;
        var on = word.Substring(bar + 1).Split(',').Select(p => int.TryParse(p, out var i) ? i : -1).ToArray();
        return on.Any(i => i < 0) ? null : (word.Substring(0, bar), on);
    }

    /// <summary>Whether this game's own timer draws: the scene host's always; another's only one that draws round its
    /// own hero (radius over 0), while no other game's draw fell in reach for a whole round of it.
    /// shortcut: two players together, both far from the scene host's, see fewer than one alone would.</summary>
    public static bool Draws(bool sceneHost, float radius, float sinceNear, float longest) =>
        sceneHost || (radius > 0f && sinceNear > longest);
}
