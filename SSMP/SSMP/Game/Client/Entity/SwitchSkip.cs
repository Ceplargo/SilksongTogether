namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7 hits, NOTES 2054) A replayed switch-on that did nothing in the scene host's game (its object already
/// on) is skipped when the copy's object turned itself off a moment before. The Phantom's Dragoon Blast switches
/// itself off 1.01 s after it comes on, in each game on its own clock: in 112111 the host's second switch-on came
/// 0.998 s after its first (still on: nothing, and off 0.012 s later), the copy's replay 1.022 s after its first met
/// a blast just off, started it again and showed its damager for 0.2 s with the host's off. A copy's object off for
/// longer, or turned off by SSMP (a replayed switch-off, a reset on exit, the Active take), comes on as today: Song
/// Knight's Terrain Detector, already on in the host's game and off in the copy's, is brought level so. Unity-free.
/// </summary>
internal static class SwitchSkip {
    /// <summary>How soon after the copy's own off a switch-on is skipped.</summary>
    // shortcut: 0.3 s stands for "both are the same self-timed off on two clocks" (one lag's spread); the upgrade is
    // the host's object age sent with the switch-on
    public const float Window = 0.3f;

    /// <summary>Whether the copy skips the replayed switch-on.</summary>
    public static bool Skips(bool hostAlreadyOn, bool copyOn, float sinceOwnOff) =>
        hostAlreadyOn && !copyOn && sinceOwnOff <= Window && SkipsSwitches();

    /// <summary>Not inlined: the live check's twin skips it, which gives false (the copy's object comes on as
    /// before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool SkipsSwitches() => true;

    /// <summary>The copy's own off time after an off now: its time, or NaN for an off by SSMP.</summary>
    public static float OwnOffAt(float before, bool bySsmp, float now) => bySsmp ? float.NaN : now;

    /// <summary>Seconds since the own off at <paramref name="ownOffAt"/>; infinite for none.</summary>
    public static float Since(float ownOffAt, float now) =>
        float.IsNaN(ownOffAt) ? float.PositiveInfinity : now - ownOffAt;
}
