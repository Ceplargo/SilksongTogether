using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 sounds B) A hanging chain's or rag's touch (ChainLinkInteraction.OnCollisionEnter2D, then
/// ChainPushReaction.TouchedLink: its touch sound, PlayChainSound) comes from the scene host's boss and its throws in
/// every game. Each copy runs about 0.05 s behind its original, or glides where its original jumped, so its body touched
/// links at its own moments: Moorwing's copy's Enemy Physics Pusher rang Greymoor_08's rags in the friend's game only
/// (2026-12-09_005511-sweep-pair2). Now a copy's touch on a link passes by, and the scene host's game sends its
/// originals' touches (PropHits, a PropHit of kind 3), at most one per link every <see cref="Gap"/>. Unity-free, so
/// SSMP.Tests tests it.
/// </summary>
internal static class ChainTouches {
    /// <summary>The least time (s) between two sent touches of one link: two physics steps (50 a second), so a link
    /// that leaves a body and touches it again is sent each time, as the host's game rings it (the game's touch sound has
    /// no limit of its own), and only contacts of one link within a step are one. Once 0.1 s per chain: a body swinging
    /// through a chain touched its links within 0.1 s of each other, and the friend's game missed 3 of 13
    /// (environment_chain_move, Moorwing's Double Flap 4, the friend-first page, 2026-12-09).</summary>
    public const double Gap = 0.04;

    /// <summary>Other games: whether a copy's touch on a chain link is passed by (no sound, no links let go).</summary>
    public static bool CopyPasses(bool copy) => copy && Shares();

    /// <summary>The scene host: whether a chain's touch is sent, the last one sent at last (s; none: NegativeInfinity).
    /// </summary>
    public static bool Due(double now, double last) => now - last >= GapOf();

    /// <summary>Which touch's last send <see cref="Due"/> reads: the link's own, or (chain_touches+burst's twin, the
    /// switch skipped) the chain's, as before, which drops a second link's touch within 0.1 s.</summary>
    public static int Key(int link, int chain) => PerLink() ? link : chain;

    /// <summary>The least time (s) between two sent touches under one <see cref="Key"/>.</summary>
    public static double GapOf() => PerLink() ? Gap : 0.1;

    /// <summary>The switch chain_touches+burst's twin skips (a skipped bool method returns false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PerLink() => true;

    /// <summary>The switch chain_touches' twin skips: each game's copies touch chains by their own bodies again.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
