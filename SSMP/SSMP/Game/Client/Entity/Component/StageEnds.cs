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
    /// <summary>
    /// (coop, 0.6 world A, 6d A; NOTES 1302) The state a stage object with a rest state is set to as this game takes the
    /// room over and wakes it (ThrownComponent.WakesResting): the follow switched it off where it last lay, in its last
    /// state, as the scene host's went back to rest. Woken so, a Skull King boulder lay on the floor in Drop (6 of 33
    /// boulder_drops runs). Null when it is at rest already; else the FSM's own way back, its Reset state when that goes
    /// to the rest state (the boulder's: collider off, parent back, damage 0, its start place), else the rest state.
    /// Not inlined: boulder_drops' twin skips it, which gives null (woken as it lay).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static string? WakeState(string active, string rest, bool resetLeadsToRest) =>
        active == rest ? null : resetLeadsToRest ? "Reset" : rest;

    /// <summary>No end here is waited on.</summary>
    public const float None = float.NaN;

    /// <summary>Seconds past the end here that the follow waits for the host's word: a round trip, an update's interval
    /// and a margin.</summary>
    public static float Grace(float roundTripS, float sendIntervalS) => roundTripS + sendIntervalS + 0.1f;

    /// <summary>
    /// (coop, 0.7.1 looks) Whether one that ended here stays off till the scene host's word says it is off, with no grace:
    /// Trobbio's fireworks (Flare Glitter 1 to 5) put themselves out 1 s after their blast. The host's game hung in that
    /// second, its word still had the firework out past the grace, and the follow lit it again: a second blast, its hurt
    /// box too, 1.2 s after the first (bomb_arming, 2026-12-20). Not inlined: bomb_arming+again skips it (false).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool StaysOut(string name) =>
        name.StartsWith("Flare Glitter ", System.StringComparison.Ordinal);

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

    /// <summary>
    /// (coop, 0.7 looks, NOTES 2789) When the end waited on began, after a frame's look: now while the copy's catch has the
    /// object put away (ThrownCopies.EndsOnCatch), so it stays off for the grace past the catch's clip too. The clip runs
    /// 0.17 s; with the datagram of the host's word that her censer is gone lost, its resend came after the clip's end,
    /// and the Last Judge's censer showed again in between.
    /// </summary>
    public static float AfterCatch(bool caught, float endedAt, float now) =>
        caught && KeepsCaught() ? now : endedAt;

    /// <summary>Not inlined: censer_catch+late skips it, which gives false: the catch is forgotten with its clip.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool KeepsCaught() => true;

    /// <summary>The switch the twin skips (a skipped bool method returns false): the follow switches such an object on
    /// again at once, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LeavesEndedOff() => true;
}
