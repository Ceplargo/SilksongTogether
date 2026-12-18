using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits) The order of DamageHero snapshots. Each snapshot carries every box's damage, on and enabled; SSMP
/// sends it reliably, so a lost one is resent about 200 ms later, after newer ones. Taken then, it turned a box back on
/// that the scene host's game had already turned off: the Phantom's Catch Hit Stab showed in the copy 270 ms late, on
/// the side the Phantom then faced (friend first under lag, run 2026-12-06_205051).
/// </summary>
internal static class DamageOrder {
    /// <summary>Older snapshots dropped in this game so far (print only; a probe's getstatic).</summary>
    public static int Dropped;

    /// <summary>Whether the snapshot of scene host epoch <paramref name="epoch"/> numbered <paramref name="count"/> is
    /// older than the last taken (<paramref name="takenEpoch"/>, <paramref name="taken"/>; -1 for none).</summary>
    internal static bool IsOld(uint epoch, ushort count, uint takenEpoch, int taken) =>
        KeepsOrder() && (epoch < takenEpoch || (epoch == takenEpoch && UpdateOrder.IsStale(count, taken)));

    /// <summary>The switch (CoopQA skip; the stale-box row's twin): false takes every snapshot as it comes, as
    /// before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsOrder() => true;
}
