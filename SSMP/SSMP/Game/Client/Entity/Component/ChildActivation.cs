using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

internal static class ChildActivation {
    internal static bool NeedsUpdate(byte[]? before, byte[] after) =>
        SharesChildStates() && (before == null || !before.SequenceEqual(after));

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SharesChildStates() => true;

    /// <summary>(coop, 0.5 enemies A) Older snapshots dropped in this game so far (child_order reads it).</summary>
    public static int Dropped;

    /// <summary>(coop, 0.5 enemies A) Whether the snapshot of scene host epoch <paramref name="epoch"/> numbered
    /// <paramref name="count"/> is older than the last taken (<paramref name="takenEpoch"/>, <paramref name="taken"/>; -1
    /// for none): a lost snapshot is resent after newer ones went, and taken late it put the Coral Judge's shield back
    /// off on the other screen, or up through her rest for a game that came in later (judge_shield under lag).</summary>
    internal static bool IsOld(uint epoch, ushort count, uint takenEpoch, int taken) =>
        KeepsOrder() && (epoch < takenEpoch || (epoch == takenEpoch && UpdateOrder.IsStale(count, taken)));

    /// <summary>(coop, 0.5 enemies A) The switch (CoopQA skip; child_order's twin): false takes every snapshot as it
    /// comes, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsOrder() => true;
}
