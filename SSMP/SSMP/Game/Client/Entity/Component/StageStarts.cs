namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 looks) Other games: a stage object (ThrownComponent's) that its copied FSM switched on here while the
/// scene host's last word still had it in. The host's word that it is out comes a network delay after the copied
/// switch-on; switched off by the follow in between and on again a frame or two later, the object lost what the copied
/// state had started in it: the Phantom's G Throw plays her pin's Pt Dust in state, and the friend's pin, switched off
/// in the frame its copied throw put it out, showed no dust (2 of 4 throws, every throw that flickered so). Now it stays
/// on for a grace while the host's word catches up; one the host's word still has in after the grace goes off, as before.
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class StageStarts {
    /// <summary>No start here is waited on.</summary>
    public const float None = float.NaN;

    /// <summary>
    /// Whether the follow leaves the object on this frame instead of switching it off as the host's word has it.
    /// <paramref name="startedAt"/>, kept per object by the caller, is when its start here began (<see cref="None"/> if
    /// none): it was off in the last frame, after the follow, and is on now while the host's word has it in.
    /// </summary>
    public static bool LeavesOn(bool hostOut, bool wasOn, bool isOn, ref float startedAt, float now, float grace) {
        if (hostOut || !isOn) {
            startedAt = None;
            return false;
        }

        if (!wasOn) startedAt = now;
        return !float.IsNaN(startedAt) && now - startedAt < grace && LeavesStartedOn();
    }

    /// <summary>What a damager of the object deals: none while the follow leaves it on (<see cref="LeavesOn"/>), as it
    /// dealt none switched off before; its own amount otherwise.</summary>
    public static int Dealt(bool leftOn, int own) => leftOn ? 0 : own;

    /// <summary>
    /// (coop, 0.7 looks, NOTES 2789) Whether an object that came on here goes off at once, not left on as a start: its
    /// boss copy's catch clip plays (ThrownCopies.EndsOnCatch), so nothing puts it out now. The Last Judge's Pull Back's
    /// copied switch-on of her censer, its datagram lost and sent again, landed after her Catch had put it away, and it
    /// was left on for the grace, 0.23 s.
    /// </summary>
    public static bool CatchEnds(bool atCatch) => atCatch && NoStartAtCatch();

    /// <summary>Not inlined: censer_catch+again skips it, which gives false: left on as a start, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool NoStartAtCatch() => true;

    /// <summary>
    /// (coop, 0.7 sounds A, NOTES 2449) Whether a damager report's switch-on of a stage object waits for the scene host's
    /// word that it is out, which brings its place. With the copied action's datagram lost, the next report switched the
    /// Last Judge's slam on where her last one had left it, 3 units off, for the 0.05 s until that word.
    /// </summary>
    public static bool BoxWaits(bool told, bool hostOut) => told && !hostOut && WaitsForWord();

    /// <summary>The switch slam_wall+start skips: the report switches it on at once, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool WaitsForWord() => true;

    /// <summary>
    /// (coop, 0.7.1 looks) Whether a stage object's parts are its own animation's alone once the host's word has it out:
    /// Trobbio's trapdoor bursts, which have no FSM. The follow held a burst's blast off till the host's word of it came;
    /// when that came after the copy's own animation had reached the blast, its hurt box was missing for up to 0.05 s and
    /// then came already grown (1 in 12 blasts; 2026-12-20_095849-sweep-pair2, Burst F). As the dancers' dives are
    /// (DanceDives.OwnParts).
    /// </summary>
    public static bool OwnParts(string name, string? parent) =>
        parent == "Bursts" && name.StartsWith("Burst ", System.StringComparison.Ordinal) && PlaysBursts();

    /// <summary>Not inlined: bomb_arming+burst skips it, which gives false: the parts follow the host's word, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PlaysBursts() => true;

    /// <summary>The switch the twin skips (a skipped bool method returns false): the follow switches such an object off
    /// at once, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LeavesStartedOn() => true;
}
