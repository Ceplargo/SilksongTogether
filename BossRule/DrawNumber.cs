using System;
using System.Collections.Generic;
using System.Globalization;

namespace BossRule;

/// <summary>
/// (0.7.2, NOTES 3440) The pure part of BreakDraws' number for a visit: each game picks one as a room loads and tells it
/// to the room's players; all keep the smallest they have heard, so whoever came first, in any order, they agree.
/// </summary>
internal static class DrawNumber {
    public const string Ask = "Break draws? ", Answer = "Break draws: ", Told = "Break draws! ";

    /// <summary>Told in place of a number as the last player leaves a room: its next visit draws anew.</summary>
    public const int Empty = -1;

    public static string Text(string prefix, int number) => prefix + number.ToString(CultureInfo.InvariantCulture);

    /// <summary>The number to keep after a word, and the answer to send if it was an ask; null for any other text.</summary>
    public static (int Number, string? Reply)? Hear(int mine, string text) {
        var asked = text.StartsWith(Ask);
        if (!asked && !text.StartsWith(Answer) && !text.StartsWith(Told) || !int.TryParse(text.Substring(Ask.Length), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var theirs)) return null;
        var kept = theirs == Empty ? mine : Math.Min(mine, theirs);
        return (kept, asked ? Text(Answer, kept) : null);
    }

    /// <summary>The seed a barrel's lava rock draws by on this visit.</summary>
    public static int RockSeed(string room, string path, int number) =>
        unchecked(SmashRule.PieceSeed(room, path) + number);

    /// <summary>(0.7.4) Whether the server sends a word to every player: the number of a room one of them just loaded.</summary>
    public static bool ToEveryone(string text) => text.StartsWith(Told);

    /// <summary>(0.7.4) The number such a word tells (Empty: none), or null for any other text.</summary>
    public static int? ReadTold(string text) => ToEveryone(text) && int.TryParse(text.Substring(Told.Length),
        NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;
}

/// <summary>
/// (0.7.4, NOTES 4160) The numbers the other players told of the rooms they went into, so a player who comes in later has
/// the room's before its scripts pick as it loads (asked for on arrival, it came 0.06 s after).
/// </summary>
internal sealed class VisitNumbers {
    private readonly Dictionary<string, int> _told = new();

    /// <summary>Another player's number for a room they loaded: the last one told counts.</summary>
    public void Told(string room, int number) => Leave(room, number, number != DrawNumber.Empty);

    /// <summary>The number to begin a visit with: the one told, or this new one.</summary>
    public int Enter(string room, int fresh) => _told.TryGetValue(room, out var told) ? told : fresh;

    /// <summary>This player leaves a room: its number stays good while another player is still in it.</summary>
    public void Leave(string room, int number, bool company) {
        if (company) _told[room] = number;
        else _told.Remove(room);
    }
}
