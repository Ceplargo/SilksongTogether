using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.3) The gate a hero came into a waiting arena by, from its walk through the room (ArenaAhead;
/// NOTES 3730: no arena can be walked past). Unity-free, so it is tested without the game.
/// </summary>
internal static class WayIn {
    /// <summary>A gate's own box: a bar higher than wide blocks a corridor, a wide one a shaft.</summary>
    public readonly record struct Box(float MinX, float MinY, float MaxX, float MaxY) {
        public bool Tall => MaxY - MinY >= MaxX - MinX;
        public float Along => Tall ? (MinX + MaxX) / 2 : (MinY + MaxY) / 2;
        public float AcrossMin => Tall ? MinY : MinX;
        public float AcrossMax => Tall ? MaxY : MaxX;
    }

    /// <summary>How far past a gate's ends a walk still goes through it, and how near its own passage reaches: two gates
    /// stand one behind the other up to 1.5 units apart (Ant_04_mid, Bay_Ship_08), Bone_18's third 4.4.</summary>
    private const float Slack = 1.5f, Near = 6f;

    /// <summary>
    /// The gate of the way in (its index, -1 for a way with no gate) and which gates stay open: that one and those
    /// beside it in the same passage or walked through before it on its outer side (away from the arena's middle:
    /// Slab_23's left passage has one 15 units before the other). The way in is the last gate the walk went through; with none, the one the hero
    /// already stood by as it got control at the room's door (Slab_23's right door).
    /// </summary>
    public static (int Gate, bool[] Open) Of(IReadOnlyList<(float X, float Y)> walk, IReadOnlyList<Box> gates,
        (float X, float Y) middle) {
        var way = -1;
        for (var i = walk.Count - 1; i > 0 && way < 0; i--) way = IndexOf(gates, g => Crosses(walk[i - 1], walk[i], g));
        if (way < 0 && walk.Count > 0) {
            var nearest = gates.Select((g, i) => (Far: Distance(walk[0], g), i)).DefaultIfEmpty((float.MaxValue, -1)).Min();
            if (nearest.Item1 <= Near) way = nearest.Item2;
        }

        return (way, gates.Select(g => way >= 0 && (Beside(gates[way], g) || Outside(gates[way], g, middle) &&
            Enumerable.Range(1, Math.Max(0, walk.Count - 1)).Any(i => Crosses(walk[i - 1], walk[i], g)))).ToArray());
    }

    private static int IndexOf(IReadOnlyList<Box> gates, Func<Box, bool> fits) {
        for (var i = 0; i < gates.Count; i++) {
            if (fits(gates[i])) return i;
        }

        return -1;
    }

    private static bool Crosses((float X, float Y) from, (float X, float Y) to, Box gate) {
        var (a, b) = gate.Tall ? (from.X, to.X) : (from.Y, to.Y);
        if (a < gate.Along == b < gate.Along) return false;
        var part = (gate.Along - a) / (b - a);
        var across = gate.Tall ? from.Y + part * (to.Y - from.Y) : from.X + part * (to.X - from.X);
        return across >= gate.AcrossMin - Slack && across <= gate.AcrossMax + Slack;
    }

    private static bool Beside(Box way, Box other) =>
        way.Tall == other.Tall && Math.Abs(way.Along - other.Along) <= Near &&
        other.AcrossMax >= way.AcrossMin && other.AcrossMin <= way.AcrossMax;

    private static bool Outside(Box way, Box other, (float X, float Y) middle) => way.Tall == other.Tall &&
        way.Along < (way.Tall ? middle.X : middle.Y) == other.Along < way.Along;

    private static float Distance((float X, float Y) at, Box gate) {
        var x = Math.Max(0, Math.Max(gate.MinX - at.X, at.X - gate.MaxX));
        var y = Math.Max(0, Math.Max(gate.MinY - at.Y, at.Y - gate.MaxY));
        return (float) Math.Sqrt(x * x + y * y);
    }
}
