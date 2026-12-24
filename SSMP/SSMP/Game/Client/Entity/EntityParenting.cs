using System.Runtime.CompilerServices;
using SSMP.Game.Client.Entity.Component;

namespace SSMP.Game.Client.Entity;

internal static class EntityParenting {
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SendsChildAnimationReliably(bool hasParent) => hasParent;

    internal static bool IsOldChildAnimation(uint epoch, ushort order, uint currentEpoch, int currentOrder) =>
        epoch < currentEpoch || (epoch == currentEpoch && UpdateOrder.IsStale(order, currentOrder));

    /// <summary>
    /// (coop, 0.7) Whether a body's clip numbered (epoch, order) plays on its copy: in the same numbering only a newer
    /// one, since a repeat (AnimationRepeats) would restart it and an older one undo a newer. Another numbering always
    /// plays: a late body's starts at epoch 0 in the scene host's game whatever its copy was set up with, and a wrong
    /// epoch must never silence a body (an old scene host's repeat can at most replay its last clip once). A late
    /// entry's catch-up, the server's last clip, plays too.
    /// </summary>
    internal static bool PlaysClip(uint epoch, ushort order, uint currentEpoch, int currentOrder, bool catchUp) =>
        catchUp || epoch != currentEpoch || !UpdateOrder.IsStale(order, currentOrder);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsWaspDetached(EntityType type) => type == EntityType.WoodWasp;

    /// <summary>(coop, 0.7 hits) Silk Boss's Finger Blade copies stay out of her native's hands: a blade's Rerise Follow
    /// parents it to the hand its GetParent found, which for a copy is the native's hand (Entity.ParentOf), off in a
    /// following game, so the copy was hidden for the rest of the fight (144636-sweep-pair4, Sing Antic: Hand R's
    /// blades missing 26 of 37). The host's position updates place a detached copy.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsBladeDetached(EntityType type) => type == EntityType.SilkFingerBlade;
}
