using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 sounds B, NOTES 2747) An enemy that drowns: the Swamp Goomba's and Swamp Mosquito's Drown FSM splashes into
/// the room's water (DoSurfaceWaterSplash), which SSMP never sent, so the friend's game showed no splash and played no
/// sound. The copy's FSM never stored the water it touched, so the copy splashes into its own game's region at the place
/// of the scene host's. Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class WaterSplashes {
    /// <summary>The same region of the same room stands within this of the scene host's (units).</summary>
    private const float Near = 0.5f;

    /// <summary>The index of this game's region at the scene host's region's place, -1 if none stands there.</summary>
    internal static int At(IReadOnlyList<(float X, float Y)> regions, float x, float y) {
        var best = -1;
        var bestOff = Near * Near;
        for (var i = 0; i < regions.Count; i++) {
            float dx = regions[i].X - x, dy = regions[i].Y - y;
            var off = dx * dx + dy * dy;
            if (off <= bestOff) {
                best = i;
                bestOff = off;
            }
        }

        return best;
    }

    /// <summary>Not inlined: drown_splash's twin skips it, which gives false (no splash goes to the other games).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Copies() => true;
}
