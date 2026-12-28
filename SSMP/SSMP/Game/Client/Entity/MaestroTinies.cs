using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3; NOTES 3792) The Song Pilgrim Maestro's three Tinies in the game that takes his room over. His Init makes
/// them and links them to him, and never ran there: he sent none, called none back, and they followed nobody. Unity-free,
/// so it is tested without the game; EntityManager.WireTinies does the linking.
/// </summary>
internal static class MaestroTinies {
    /// <summary>How many a Maestro has: his Fly 1 to Fly 3.</summary>
    internal const int Count = 3;

    /// <summary>A Tiny dead, or on its way back from it: in his Dead Flies, where his call finds it.</summary>
    internal static bool WaitsDead(string state) => state is "Death Fx" or "Die" or "Dead" or "Set Pos" or "Swoop In Pause" or
        "Swoop In" or "Forum Constraints";

    /// <summary>
    /// Which Maestro each Tiny is given to, by its index (-1: none): the nearest with a place left. Hang_04 has three
    /// Maestros and nine Tinies, and nothing but the place tells whose one is.
    /// </summary>
    internal static int[] Deal(IReadOnlyList<(float X, float Y)> maestros, IReadOnlyList<(float X, float Y)> tinies) {
        var dealt = tinies.Select(_ => -1).ToArray();
        var pairs = from t in Enumerable.Range(0, tinies.Count) from m in Enumerable.Range(0, maestros.Count)
            let dx = tinies[t].X - maestros[m].X let dy = tinies[t].Y - maestros[m].Y orderby dx * dx + dy * dy select (t, m);
        foreach (var (t, m) in pairs) {
            if (dealt[t] == -1 && dealt.Count(d => d == m) < Count) dealt[t] = m;
        }

        return dealt;
    }

    /// <summary>The switch of the linking. Not inlined: maestro_tinies' twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Wires() => true;
}
