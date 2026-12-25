using System;
using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7.2, NOTES 3440) The pure part of BreakDraws' number for a visit: each game picks one as a room loads and tells it
/// to the room's players; all keep the smallest they have heard, so whoever came first, in any order, they agree.
/// </summary>
internal static class DrawNumber {
    public const string Ask = "Break draws? ", Answer = "Break draws: ";

    public static string Text(string prefix, int number) => prefix + number.ToString(CultureInfo.InvariantCulture);

    /// <summary>The number to keep after a word, and the answer to send if it was an ask; null for any other text.</summary>
    public static (int Number, string? Reply)? Hear(int mine, string text) {
        var asked = text.StartsWith(Ask);
        if (!asked && !text.StartsWith(Answer) || !int.TryParse(text.Substring(Ask.Length), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var theirs)) return null;
        var kept = Math.Min(mine, theirs);
        return (kept, asked ? Text(Answer, kept) : null);
    }

    /// <summary>The seed a barrel's lava rock draws by on this visit.</summary>
    public static int RockSeed(string room, string path, int number) =>
        unchecked(SmashRule.PieceSeed(room, path) + number);
}
