using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7 sounds A, E1 and E6) Which objects hear another player's Needolin, and the room message that tells it. Mr
/// Mushroom (his Control's Hidden, Appearing, Idle and Sing) and a small thread memory (its FSM's Fade Up Minor to Burst?
/// Hold.) answer only the Needolin their own game hears (CheckHeroPerformanceRegion, HeroPerformanceRegion.IsPerforming),
/// so on the other screen he stayed hidden and the memory showed no glow or words (NOTES 1301, 608). Unity-free, so
/// BossRule.Tests compiles it.
/// </summary>
internal static class NeedolinHearing {
    public const string Prefix = "Needolin Heard:";

    /// <summary>The objects, by name, that hear the others: Mr Mushroom's NPC and a small thread memory (E6's rooms).</summary>
    public static readonly string[] Names = ["Mr Mushroom NPC", "thread_memory"];

    /// <summary>How often a game whose hero keeps playing tells the room again, and how long a word holds.</summary>
    public const float Every = 0.5f;
    public const float Holds = 1.5f;

    /// <summary>Whether this game tells the room: its playing changed, or it plays and Every has passed.</summary>
    public static bool Sends(bool playing, bool sentPlaying, float now, float lastSent) =>
        playing != sentPlaying || playing && now - lastSent >= Every;

    /// <summary>The message: the player, whether they play, and their performance region's centre.</summary>
    public static string Format(string player, bool playing, float x, float y) =>
        $"{Prefix}{player}|{(playing ? 1 : 0)}|{x.ToString("R", CultureInfo.InvariantCulture)}|"
        + y.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>A message's body (after the prefix) read back, or null when it is not one.</summary>
    public static (string Player, bool Playing, float X, float Y)? Parse(string body) {
        // a player's name may hold the separator: the last three parts are the numbers
        var parts = body.Split('|');
        if (parts.Length < 4) return null;
        var n = parts.Length;
        if (!float.TryParse(parts[n - 2], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
            !float.TryParse(parts[n - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return null;
        return (string.Join("|", parts, 0, n - 3), parts[n - 3] == "1", x, y);
    }

    /// <summary>The stronger of two HeroPerformanceRegion.AffectedState values (0 None, 1 ActiveInner, 2 ActiveOuter):
    /// inner over outer over none.</summary>
    public static int Stronger(int own, int other) => Rank(other) > Rank(own) ? other : own;

    private static int Rank(int state) => state switch { 1 => 2, 2 => 1, _ => 0 };
}
