using System.Globalization;

namespace BossRule;

/// <summary>One drawn world rumble: its manager's path, its group, which of the group's rumbles, which of that one's
/// sounds (-1: none), its length and the wait until the next, both in seconds.</summary>
internal readonly record struct RumbleDraw(string Path, int Group, int Which, int Sound, float Length, float Wait);

/// <summary>
/// (0.7.2, NOTES 3484) The room word for a world rumble the scene host's game drew (Coral_11's dust storms, a map zone's
/// rumbles), and whether a game's own loop draws one now. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class RumbleWords {
    public static string Word(RumbleDraw d) =>
        string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3:R}|{4:R}|{5}", d.Group, d.Which, d.Sound, d.Length, d.Wait, d.Path);

    /// <summary>A word's draw, or null for one that is none (the path, last, may hold "|").</summary>
    public static RumbleDraw? Parse(string word) {
        var parts = word.Split(['|'], 6);
        if (parts.Length != 6 || !Whole(parts[0], out var group) || !Whole(parts[1], out var which) ||
            !Whole(parts[2], out var sound) || !Seconds(parts[3], out var length) || !Seconds(parts[4], out var wait)) return null;
        return new RumbleDraw(parts[5], group, which, sound, length, wait);
    }

    /// <summary>
    /// A game's loop is about to draw a rumble: null, it draws; else it draws none and asks again in that many seconds. The
    /// others in a room draw none (they start the scene host's when told). The one that takes the room over waits until
    /// due, when the last one's next was to come.
    /// </summary>
    public static float? Hold(bool follows, double now, double due) => follows ? 1f : due > now ? (float) (due - now) : null;

    private static bool Whole(string text, out int value) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    private static bool Seconds(string text, out float value) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0 && value < 3600;
}
