using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7 sounds A, NOTES 1723) The room word for a dock pipe trapdoor (the game's Trapdoor) one game opened: its path, its
/// direction and whether it opened silently ("path|direction|skip"). Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class TrapdoorWords {
    /// <summary>Whether this game's opening is told to the room: its own (not another game's word) and of a trapdoor
    /// with no saved value (a saved one reaches the other games by its save).</summary>
    public static bool Tells(bool echoing, bool saved) => !echoing && !saved;

    public static string Word(string path, int direction, bool skip) =>
        path + "|" + direction.ToString(CultureInfo.InvariantCulture) + "|" + (skip ? "1" : "0");

    /// <summary>A word's parts, or null for one that is not a trapdoor word (the path may hold "|").</summary>
    public static (string Path, int Direction, bool Skip)? Parse(string word) {
        var last = word.LastIndexOf('|');
        if (last <= 0) return null;
        var mid = word.LastIndexOf('|', last - 1);
        if (mid <= 0 || !int.TryParse(word.Substring(mid + 1, last - mid - 1), NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var direction)) return null;
        var skip = word.Substring(last + 1);
        if (skip != "0" && skip != "1") return null;
        return (word.Substring(0, mid), direction, skip == "1");
    }
}
