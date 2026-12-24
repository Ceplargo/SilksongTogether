using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits) The order of an entity's states sent only when they change. RotationComponent sends the scene host's
/// angle each time it changes, in SSMP's reliable entity data, so a lost packet's angle is sent again later, after newer
/// ones: the Conchflies' Driller A turned 0 to 180 degrees in its Air Antic1 U, the relay dropped the update with 105,
/// the copy reached 180, and the resend set it back to 105, where it stayed 1.9 s with its drill box 75 degrees off,
/// since the host's angle no longer changed (friend first at lag 50, 3 of 4 runs; NOTES 1904). Each such state now
/// carries its sender's scene host epoch and number, and a copy drops one older than the last it applied, as the thrown
/// objects and loops do: the turn, a root collider's on and off (ColliderComponent) and the children's places
/// (ChildPlacesComponent, the Rhino's Shell). The epoch (as DamageOrder's): a third player's game is told of no host
/// change, so with numbers alone it kept the old host's last and dropped the new host's first changes as older (a new
/// host's counter starts where its own last stood), until the new count passed the old one (NOTES 1971). Through Steam's
/// lobby reliable data arrives in order (NOTES 1876): this is the invite-code way's. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class TurnOrder {
    /// <summary>Whether a state from epoch <paramref name="epoch"/> numbered <paramref name="number"/> is applied, the
    /// last applied being <paramref name="last"/> (-1 for none) of <paramref name="lastEpoch"/>: not when it is from an
    /// older host's time, or that one or older of the same, a resend overtaken.</summary>
    public static bool Applies(uint epoch, ushort number, uint lastEpoch, int last) =>
        !DropsOld() || epoch > lastEpoch || (epoch == lastEpoch && !UpdateOrder.IsStale(number, last));

    /// <summary>The switch stale_turn's twin skips: a resent older state is applied again, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DropsOld() => true;

    /// <summary>stale_turn's forced loss, skipped in the scene host's game: after each change the one before it is sent
    /// again, with its own older number, as a lost packet's resend comes. Always true in play.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsInOrder() => true;
}
