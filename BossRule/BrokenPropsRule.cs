using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.1 world; NOTES 3207) The pure part of BrokenProps: how a room's broken props are written for a player who comes
/// in, and which prop of that player's game each one is.
/// </summary>
internal static class BrokenPropsRule {
    /// <summary>A prop's place is where it stood as the room loaded, the same in every game: this far apart at most.</summary>
    public const float Reach = 0.5f;

    /// <summary>An airship bobs: its wheel, listed again as the ship is made anew (ShipsBack), was up to 0.59 off the place
    /// it had as the room loaded, and the other games knew no wheel there (0.7.3, NOTES 3669). It keeps the first one's.</summary>
    public const float Bob = 1.5f;

    /// <summary>One message's text holds this many characters of props at most (a packet takes 1400 bytes).</summary>
    public const int Longest = 700;

    /// <summary>(0.7.3, NOTES 3768) Whether a thing flung out of a broken prop is a piece of it alone, by all the scripts on
    /// it: it bounces, spins or rolls, and nobody can take it or be hurt by it.</summary>
    public static bool Debris(IEnumerable<string> scripts) =>
        scripts.All(s => s is "NonBouncer" or "ObjectBounce" or "SpinSelf" or "CogRollThenFallOver");

    /// <summary>The answer to a player's ask, in as many messages as it needs: the asker, then each prop after a tab as
    /// x|y|name. One with no prop when none is broken, so the asking game asks no more.</summary>
    public static List<string> Write(string asker, IEnumerable<(string Name, float X, float Y)> broken) {
        var sent = new List<string> { asker };
        foreach (var (name, x, y) in broken) {
            var one = FormattableString.Invariant($"\t{x:0.###}|{y:0.###}|{name}");
            if (sent[^1].Length > asker.Length && sent[^1].Length + one.Length > asker.Length + Longest) sent.Add(asker);
            sent[^1] += one;
        }

        return sent;
    }

    /// <summary>One message read back, or null for anything else.</summary>
    public static (string Asker, List<(string Name, float X, float Y)> Broken)? Read(string text) {
        var parts = text.Split('\t');
        if (parts[0] == "") return null;
        var broken = new List<(string, float, float)>();
        for (var i = 1; i < parts.Length; i++) {
            var prop = parts[i].Split(['|'], 3);
            if (prop.Length != 3 || !Number(prop[0], out var x) || !Number(prop[1], out var y)) return null;
            broken.Add((prop[2], x, y));
        }

        return (parts[0], broken);
    }

    /// <summary>Which prop here a sent one is: the nearest of its name within reach, or -1. shows: which props can be
    /// shown broken; one that can't is taken only when no other is there (an airship's hidden original has its wheel in the
    /// same place, 0.7.3, NOTES 3667).</summary>
    public static int Pick(IReadOnlyList<(string Name, float X, float Y)> here, (string Name, float X, float Y) sent,
        Func<int, bool>? shows = null, float reach = Reach) {
        var (best, nearest, shown) = (-1, reach * reach, false);
        for (var i = 0; i < here.Count; i++) {
            if (here[i].Name != sent.Name) continue;
            var (dx, dy) = (here[i].X - sent.X, here[i].Y - sent.Y);
            var (far, can) = (dx * dx + dy * dy, shows?.Invoke(i) != false);
            if (far > reach * reach || shown && !can || shown == can && far > nearest) continue;
            (best, nearest, shown) = (i, far, can);
        }

        return best;
    }

    private static bool Number(string text, out float value) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
