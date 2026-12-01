namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.5 enemies A K4) Other games: a stage object (ThrownComponent's StageFollowed) that its own FSM switched off
/// here while the scene host's last word still had it out. The host's goes off about when this one does, and the host's
/// word that it is off comes a network delay later; switched on again in between, the object started over (Init, then
/// Antic) and was given the host's last state: each of Trobbio's Flare Glitters, at its end, showed its blast's hurt box
/// (Trobbio_dazzle_flash (1)/Damager) for a frame with nothing in the host's game, every burst (Library_13, NOTES 728).
/// Now it stays off for a grace while the host's word catches up; one the host's word still has out after the grace
/// comes back, as before. Unity-free, so it is tested without the game.
/// </summary>
internal static class StageEnds {
    /// <summary>No end here is waited on.</summary>
    public const float None = float.NaN;

    /// <summary>Seconds past the end here that the follow waits for the host's word: a round trip, an update's interval
    /// and a margin.</summary>
    public static float Grace(float roundTripS, float sendIntervalS) => roundTripS + sendIntervalS + 0.1f;

    /// <summary>
    /// Whether the follow leaves the object off this frame instead of switching it on as the host's word has it.
    /// <paramref name="endedAt"/>, kept per object by the caller, is when its end here began (<see cref="None"/> if
    /// none): it was on in the last frame, after the follow, and is off now while the host's word has it out.
    /// </summary>
    public static bool LeavesOff(bool hostOut, bool wasOn, bool isOn, ref float endedAt, float now, float grace) {
        if (!hostOut || isOn) {
            endedAt = None;
            return false;
        }

        if (wasOn) endedAt = now;
        return !float.IsNaN(endedAt) && now - endedAt < grace && LeavesEndedOff();
    }

    /// <summary>The switch the twin skips (a skipped bool method returns false): the follow switches such an object on
    /// again at once, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LeavesEndedOff() => true;
}
