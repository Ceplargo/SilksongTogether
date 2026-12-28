using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) How ThrownComponent.Give enters a state the scene host's update sends at once
/// (ThrownSends.AtOnce: the Widow's bell's End Pause, which rings bell_impact_new_bell), so the copy plays it once. Her
/// slams rang the friend's game 283 times against the host's 239 (probe_widow_slams, 2026-12-08_104907-pair2), from two
/// paths. Next frame (32 of the 43 extras): the copy, placed on the host's path, was still above End Pause's own line
/// (y over Ground Y - 0.1 goes back to Air), so the given End Pause rang and turned back to Air at once, and the copy's
/// own Air rang it again a frame later; so the copy is put at the host's place first, where the host's End Pause stood.
/// Spawn (11): a bell fresh from the pool was given End Pause before its PlayMakerFSM.Start, which, not Started, entered
/// the state again with all its actions (as Entity's takeover notes); so the FSM is marked Started once given it.
/// Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class GivenStates {
    /// <summary>Whether the copy is put at the scene host's place before the state is entered. (0.7.3) So is a dead pirate's
    /// loose piece as it blows up: a falling one is about 0.07 s behind, 2.4 units.</summary>
    public static bool PlacesFirst(string name, string fsm, string state) => Places() &&
        (ThrownSends.AtOnce(name, fsm, state) || FollowedCorpses.IsPiece(name) && state == FollowedCorpses.Blown);

    /// <summary>Whether the FSM is marked Started once given the state (it was not yet).</summary>
    public static bool MarksStarted(string name, string fsm, string state, bool started) => !started && Starts() && ThrownSends.AtOnce(name, fsm, state);

    /// <summary>
    /// (0.7 sounds B) Bounce states a copy enters at the scene host's place, given or gone through (ThroughStates). The
    /// Bell Beast's AtkBells: with the friend's game frozen 150 ms as they fell (2026-12-09_162838-sweep-pair2, Burst
    /// Antic, friend first, lag 50), the copy was still under the ground when the host's update (In Air, after its
    /// First Bounce) came; it went through First Bounce there and its own In Air landed it again at once: Bounce's
    /// bell_impact_new_bell 0.4 s before the host's.
    /// </summary>
    private static readonly (string Prefix, string Fsm, string State)[] PlaceRows = [
        ("BoneBeast AtkBell", "Control", "First Bounce"),
        ("BoneBeast AtkBell", "Control", "Bounce"),
        // (0.7.3) the Blue Whale's vines: which one grows is drawn by the place, the same in every game (BossRule's VineDraws)
        ("Lifeblood Vines Parent", "Control", "Grow Regular"),
        ("Lifeblood Vines Parent", "Control", "Grow Alt")
    ];

    /// <summary>Whether the copy is put at the scene host's place before it enters this state (given or gone
    /// through).</summary>
    public static bool PlacesBefore(string name, string fsm, string state) => PlacesBounces() &&
        System.Array.Exists(PlaceRows, r => name.StartsWith(r.Prefix, System.StringComparison.Ordinal) && fsm == r.Fsm && state == r.State);

    /// <summary>
    /// (0.7 sounds B) States a copy leaves for a given state only at the scene host's place. The Widow's bell given End
    /// Pause (placed where the host's stood, under Air's ground line) and then Air in the same frame: its own Air, entered
    /// there, took it straight back to End Pause, which rang again in the same frame, while the host's bell, back in Air,
    /// was already over the line. 22 of 22 same-frame doubles in six dense-freeze probe runs were a bell's first ring
    /// from the pool, the ring with no FSM first; the call log showed Set(End Pause), its ring, Set(Air), two state
    /// entries and the second ring (probe_widow_stall with PROBE_CALLLOG, 2026-12-10_045541 to _050445-pair2).
    /// </summary>
    private static readonly (string Prefix, string Fsm, string From, string To)[] LeaveRows = [
        ("Spinner AtkBell", "Control", "End Pause", "Air")
    ];

    /// <summary>Whether the copy is put at the scene host's place before it leaves one state for the given one.</summary>
    public static bool PlacesLeaving(string name, string fsm, string from, string to) => PlacesAir() &&
        System.Array.Exists(LeaveRows, r => name.StartsWith(r.Prefix, System.StringComparison.Ordinal) && fsm == r.Fsm &&
                                            from == r.From && to == r.To);


    /// <summary>
    /// (0.7 hits) States a copy enters at the scene host's place when given them. The Skull King's boulders (FSM Control)
    /// are reused: Break waits 2 s, then Reset (back to its Start Pos) and Dormant, and Boulders Battle may send DROP in
    /// that frame, so the host's update jumps Break to Drop Antic. The copy, given Drop Antic where it had landed, ran it
    /// there: its shake at the floor, and Drop Antic's AnimatePositionBy slid its "boulder" child (the sprite and its hurt
    /// box) from the floor, which stayed there when the follow lifted the root, one fall height low (16.5 and 13.3 units;
    /// about 10 of 469 Skull King recordings, each a re-drop 2.0 s after its Break).
    /// </summary>
    private static readonly (string Prefix, string Fsm, string State)[] DropRows = [
        ("Bone_Boulder SK", "Control", "Drop Antic")
    ];

    /// <summary>Whether the copy is put at the scene host's place before it is given this state.</summary>
    public static bool PlacesDrop(string name, string fsm, string state) =>
        PlacesDrops() &&
        System.Array.Exists(DropRows, r => name.StartsWith(r.Prefix, System.StringComparison.Ordinal) && fsm == r.Fsm && state == r.State);

    /// <summary>The switch the drop twin skips: Drop Antic entered where the copy stands, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlacesDrops() => true;

    /// <summary>
    /// (0.7 hits) The child a placed drop puts back at its rest place before the drop state starts, and that local place:
    /// the boulder's Dormant sets its "boulder" child (the sprite and its hurt box) to (0, 1) and Drop Antic slides it by
    /// (0, -1.4) over 0.35 s. A copy still in Break when the scene host's update jumps Break to Drop Antic never ran
    /// Dormant, so its child kept the last drop's -1.4 and slid another: 1.40 units under the host's (PRE07,
    /// 2026-12-12_133951 test PC pair 1, boulder_breaks' re-drop, y 24.61 against 26.01). Null for none.
    /// </summary>
    public static (string Child, float X, float Y)? DropChild(string name, string fsm, string state) =>
        ResetsDropChild() && PlacesDrop(name, fsm, state) ? ("boulder", 0f, 1f) : null;

    /// <summary>
    /// (0.7.1 hits) States a copy enters as its own FSM would (ThrownComponent.EntersInside). Lost Lace's ground tendril
    /// just outside her arena (x 4 to 5 or 54 to 55) leaves Antic by its arena test, is put at the edge, and enters Antic
    /// again. Given Antic from outside the FSM, PlayMaker ran that whole turn inside the first Antic's actions and then
    /// went on with the rest of them: its Wait (1 s) ran twice a frame, and the whip came at 0.5 s in the friend's game
    /// (10 of 22 such groups, none of the host's 22; NOTES 2830).
    /// shortcut: this tendril only; any given state whose first actions send an event has it, so add its row when seen.
    /// </summary>
    private static readonly (string Prefix, string Fsm, string State)[] InsideRows = [
        ("Lost Lace Ground Tendril", "Control", "Antic")
    ];

    /// <summary>Whether the copy's FSM enters this given state as if by its own step.</summary>
    public static bool EntersInside(string name, string fsm, string state) => EntersAsItsOwn() &&
        System.Array.Exists(InsideRows, r => name.StartsWith(r.Prefix, System.StringComparison.Ordinal) && fsm == r.Fsm && state == r.State);

    /// <summary>The switch the inside twin skips: entered from outside the FSM, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EntersAsItsOwn() => true;

    /// <summary>
    /// (0.7.1 hits) Whether such an FSM is started before it is given the state. A brand-new object's is not yet: its
    /// PlayMakerFSM.Start comes later that frame. The tendril's first event from Antic (out of her arena) then started
    /// it, which entered Antic again and put the tendril at the edge, and PlayMaker went on with the first event: past
    /// both edge tests now, so the tendril went back to the pool and was missing in the friend's game (NOTES 2832).
    /// </summary>
    public static bool StartsFirst(bool started) => !started && StartsNew();

    /// <summary>The switch the new-object twin skips: the FSM is given the state unstarted, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartsNew() => true;

    /// <summary>The switch the child twin skips: the child keeps where its last drop left it, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ResetsDropChild() => true;

    /// <summary>The switch the leave twin skips: Air entered where the copy stands, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlacesAir() => true;

    /// <summary>The switch the bounce twin skips: the bounce entered where the copy stands, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlacesBounces() => true;

    /// <summary>The switch the twin skips: entered where the copy stands, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Places() => true;

    /// <summary>The switch the second twin skips: PlayMakerFSM.Start enters it again, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Starts() => true;
}
