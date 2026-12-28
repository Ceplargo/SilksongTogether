using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) The pustules on the Blue Whale's vines. A player's needle breaks one before it bursts. Another player's
/// attack is replayed as one that kills nothing (NonLethal), which a pustule does not count, so in the other games it
/// burst all the same, and its bullets hurt. The game whose player broke it tells the others (PropHits, kind 8): the
/// vine's number, the pustule's place in the vine, and the last update of the scene host's it had. Unity-free, so
/// SSMP.Tests tests it.
/// </summary>
internal static class VinePustules {
    /// <summary>Whether a stage object is one of her nine vines.</summary>
    public static bool IsVine(string name) => name.StartsWith("Lifeblood Vines Parent", StringComparison.Ordinal);

    /// <summary>Whether a vine's state is a growth.</summary>
    public static bool Grows(string? state) => state is "Grow Regular" or "Grow Alt";

    /// <summary>Whether a sent break is this game's to take: its own pustule is out in this state, and the break is of
    /// this growth (<paramref name="grew"/>, the scene host's update it began with, null for none), not of an earlier one
    /// the network brought late.</summary>
    public static bool Takes(string? state, ushort seen, ushort? grew) =>
        state is "Active" or "Sizzle" && grew is { } began && (short) (seen - began) >= 0;

    /// <summary>The switch the twin skips: each game's own pustules, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
