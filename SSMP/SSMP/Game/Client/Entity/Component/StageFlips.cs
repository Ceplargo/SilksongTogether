using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed stage object drawn the way round the scene host's is. Each game's own FSM flips an Ant
/// Trapper's barb at random as it is thrown (RandomlyFlipScale): its place and turn were followed, its flip was not, so
/// 31 of 69 barbs lay mirrored on the other players' screens, their boxes 0.23 units off. A neighbour's blast then reached
/// one in one game only: it went off there 2.7 s before the host's, and again with it
/// (2026-12-17_103645-sweep-pair2, Intro Barb RA). (0.7.3) The Blue Whale's vines are flipped so too, and the
/// spikes of Grand Mother Silk's floors (Art). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class StageFlips {
    /// <summary>The starts of the names of the objects whose FSM flips them at random.</summary>
    private static readonly string[] Names = ["Trapper Barb Trap", "Intro Barb", "Lifeblood Vines Parent", "Art"];

    /// <summary>The copy's x scale, with the sign of the scene host's object's.</summary>
    public static float ScaleX(string name, float x, bool hostFlipped) {
        if (x < 0f == hostFlipped) return x;
        foreach (var start in Names) {
            if (name.StartsWith(start, StringComparison.Ordinal) && Follows()) return -x;
        }

        return x;
    }

    /// <summary>The switch the twin skips: each game's own flip, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
