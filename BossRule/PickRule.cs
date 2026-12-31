using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4160) The pure part of the shared picks: the same script, at its same pick, draws the same number in
/// every game of the room's players.
/// </summary>
internal static class PickRule {
    /// <summary>Which pick it is, the same in every game: an action of a state of one script of a room. The order: its
    /// places among its parent's children, which tell two objects of one path apart.</summary>
    public static int Key(string room, string path, string order, string fsm, string state, int action) =>
        SmashRule.Seed(string.Join("\n", room, path, order, fsm, state, action));

    /// <summary>What it draws by: the visit's number (DrawNumber) and how many times it has picked before.</summary>
    public static int Seed(int number, int key, int times) => SmashRule.Seed(string.Join("\n", number, key, times));

    /// <summary>Whether a script's picks stay each game's own: a minigame's, which each player plays alone, and those of
    /// a thing made as it is needed (a clone's place among the others differs in each game).</summary>
    public static bool Own(string path) =>
        path.Contains("(Clone)") || path.Contains("Flea Game - ") || path.Contains("Dice Game") ||
        path.Contains("Catching Game") || path.Contains("Pin Challenge");
}

/// <summary>How many times each pick of the room has been made on this visit.</summary>
internal sealed class PickCounts {
    public const string Ask = "Picks? ", Tell = "Picks: ";

    /// <summary>One message's text holds about this many characters at most (a packet takes 1400 bytes).</summary>
    private const int Longest = 700;

    private readonly Dictionary<int, int> _times = new();

    /// <summary>The picks before this one, which counts too from now on.</summary>
    public int Next(int key) {
        _times.TryGetValue(key, out var before);
        _times[key] = before + 1;
        return before;
    }

    /// <summary>How often this pick was made, and a line-up's word for it (SharedStarts).</summary>
    public int this[int key] {
        get => _times.TryGetValue(key, out var times) ? times : 0;
        set => _times[key] = value;
    }

    public void Clear() => _times.Clear();

    /// <summary>The counts for a player who came in, in as many messages as they need: the name, then each pick after a
    /// tab as key:times.</summary>
    public List<string> Write(string asker) {
        var sent = new List<string> { Tell + asker };
        foreach (var (key, times) in _times.Select(t => (t.Key, t.Value))) {
            if (sent[^1].Length > Longest) sent.Add(Tell + asker);
            sent[^1] += FormattableString.Invariant($"\t{key:x}:{times}");
        }

        return sent;
    }

    /// <summary>The counts of the game that runs the room, for this player: they replace this game's. False for any
    /// other text and for another player's.</summary>
    public bool Take(string text, string? me) {
        var parts = text.Split('\t');
        if (parts[0] != Tell + me) return false;
        foreach (var one in parts.Skip(1)) {
            var at = one.IndexOf(':');
            if (at > 0 && int.TryParse(one.Substring(0, at), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var key) &&
                int.TryParse(one.Substring(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var times)) _times[key] = times;
        }

        return true;
    }
}
