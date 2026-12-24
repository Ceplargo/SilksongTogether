using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed stage copy's part that its own FSM switched off while the scene host's update in
/// hand still shows it on stays off until the host's word turns off too, for at most OwnBounce.MaxHold (the named rows'
/// copies alone, Named: no other followed copy was run with it). The follow sets each
/// part as the host's last word says after the copy's own FSM has run, so the Fourth Chorus's lava rocks, which blow
/// up in their own FSM in every game (Explosion on, then off), had their Explosion switched on again by the follow in
/// the frame their own FSM switched it off: the host's off came 17 to 60 ms later, and each switch-on played the
/// explosion's shake and splash again (8 of the friend's 19 Explosion starts, Bone_East_08, rocks probe 2). Unity-free,
/// so SSMP.Tests tests it.
/// </summary>
internal static class OwnOff {
    /// <summary>(Hits, NOTES 2386) The copies the two holds were shown to need, by object name prefix: the Fourth
    /// Chorus's lava rocks (SongGolemRocks), stage copies; (0.7 hits) the Dock Foremen's lava rocks, thrown by their
    /// Dock Flyers and the barrels' stage copies: a copy that blew by its own fuse after the host's 0.065 s blast had
    /// its Explosion switched off by the host's word in that frame and every frame after, so the friend's game showed
    /// no blast box (Dock_09 at lag 50, 2026-12-12_022145-sweep-pair2: the copy's own blast 0.138 s after the host's).
    /// (0.7.1 looks) Trobbio's tornado pops the same: the one update with a pop's blast on was lost, and the friend's game
    /// showed no box of it (2026-12-20_063848-sweep-pair2, lag 50).
    /// A copy nobody ran with them follows the host's word at once: the Skull Tyrant's boulders fired their own LAND in
    /// the air and HoldsOn left their Impact Damager on there.</summary>
    private static readonly string[] Rows = ["SG Lava Rock", "DF Lava Rock", "Delayed Pop Explosion Trobbio"];

    /// <summary>(Hits, NOTES 2386) Whether this copy's parts get the two holds: a named row's.</summary>
    public static bool Named(string name) {
        foreach (var row in Rows) {
            if (name.StartsWith(row, System.StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>Whether the copy's own code switched the part off since the follow left it on, the host's word still on.
    /// </summary>
    public static bool TurnedOff(bool leftOn, bool nowOn, bool hostOn) => leftOn && !nowOn && hostOn && Keeps();

    /// <summary>Whether the follow leaves it off: its own off within MaxHold (StaysEnded's copies: however long ago) and
    /// the host's word still on.</summary>
    public static bool Holds(float offAt, float now, bool hostOn, bool staysEnded = false) =>
        hostOn && now - offAt >= 0f && !float.IsNegativeInfinity(offAt) && (staysEnded || now - offAt <= OwnBounce.MaxHold) && Keeps();

    /// <summary>(0.7.1 looks, NOTES 3053) A copy whose own off is the end of it: Trobbio's tornado pops. A pop's blast has an
    /// Animator that stands still off its game's camera, so the host's blast above its screen keeps its hurt box on for 1 s,
    /// till the pop is recycled, where the copy's ends in 0.06 s. With the hold's cap the follow switched that box on again
    /// every 0.26 s, for one frame, with no blast to see (all 8 rows of 2026-12-20_110655 to 123345-sweep-pair2).</summary>
    public static bool StaysEnded(string name) =>
        name.StartsWith("Delayed Pop Explosion Trobbio", System.StringComparison.Ordinal) && EndsForGood();

    /// <summary>(0.7.1 looks, NOTES 3054) Whether the copy's own blast, begun before the host's word (OwnOn: onAt held),
    /// has ended by itself with that word still off. The host's late on then switched the ended box on again for a frame
    /// (the Dock Foremen's rocks, 2026-12-20_115525-sweep, 0.094 s after the lead's blast began, twice in 16).</summary>
    public static bool EndedFirst(bool leftOn, bool nowOn, bool hostOn, float onAt) =>
        leftOn && !nowOn && !hostOn && !float.IsNegativeInfinity(onAt) && EndsFirst();

    /// <summary>Whether the follow leaves it off: it ended first (EndedFirst) within MaxHold (StaysEnded's copies: however
    /// long ago), the host's word now on.</summary>
    public static bool HoldsEnded(float endAt, float now, bool hostOn, bool staysEnded = false) =>
        hostOn && !float.IsNegativeInfinity(endAt) && now - endAt >= 0f && (staysEnded || now - endAt <= OwnBounce.MaxHold) &&
        EndsFirst();

    /// <summary>The switch pop_ends+late's twin skips: the host's late on opens the ended box again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EndsFirst() => true;

    /// <summary>(0.7.1 looks) Whether the follow drops this pop copy's hurt box: never, but under pop_ends+missing's twin,
    /// which skips KeepsBlasts and drops every fourth pop's, so pop_ends' missing-blast line is shown red (the project's ruling: no switch made a friend's blast go missing).</summary>
    public static bool Drops(int number) => number % 4 == 0 && !KeepsBlasts();

    /// <summary>The switch pop_ends+missing's twin skips.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsBlasts() => true;

    /// <summary>The switch pop_ends' twin skips: the hold ends after MaxHold again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EndsForGood() => true;

    /// <summary>(OwnOn) Whether the copy's own code switched the part on since the follow left it off, the host's word
    /// still off: its own start came before the host's (the friend's rock blew first).</summary>
    public static bool TurnedOn(bool leftOn, bool nowOn, bool hostOn) => !leftOn && nowOn && (!hostOn || KeepsOwnStart()) && Keeps();

    /// <summary>(OwnOn) Whether the follow leaves it on: its own start within MaxHold and the host's word still off.
    /// </summary>
    public static bool HoldsOn(float onAt, float now, bool hostOn) =>
        !hostOn && now - onAt >= 0f && now - onAt <= OwnBounce.MaxHold && Keeps();

    /// <summary>(OwnOn, 0.7.1 looks) Whether a part shares the own start of a part it sits under: on already (its own
    /// active flag) as that one comes on by the copy's own code (the pop's Hero Damager, left on under its Explosion while
    /// that was off, switched off for a frame by the host's off word as the Explosion blew: probe_pop_blink, drop).</summary>
    public static bool SharesStart(bool under, bool partOn) => under && partOn && StartsUnder();

    /// <summary>The switch pop_ends+under's twin skips: the part under keeps no own start, and blinks.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartsUnder() => true;

    /// <summary>(OwnOn, 0.7.1 looks) Whether the host's on word clears the copy's own start: no more. Its own start is
    /// kept (begun before or with the host's on), so the host's off cuts no blast its own FSM still runs (HoldsOn, till
    /// its own end or MaxHold). The host's late on a frame before its off cleared it, and the off switched Trobbio's
    /// pop's Hero Damager off for a frame mid-blast (probe_pop_blink; a test PC's 2026-12-20_202124). A stale own start
    /// (more than MaxHold before this on) is still cleared, so a recycled pop's new blast keeps its host's timing.</summary>
    public static bool ForgetsStart(bool hostOn, float onAt, float now) =>
        hostOn && (now - onAt > OwnBounce.MaxHold || !KeepsOwnStart());

    /// <summary>The switch pop_ends+own's twin skips: the host's on clears the own start, and the off cuts its blast.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsOwnStart() => true;

    /// <summary>The switch a twin skips: the follow switches the part on again at once.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Keeps() => true;
}
