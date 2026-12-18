using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7 hits, NOTES 2068) Other games: a damager update's switch-on of a copy's object that a replayed
/// ActivateGameObject also switches on waits for that replay, which brings the object's pose and size (the Blade
/// Spider's Blades: on at 0.75 of their size, then grown by ScaleTo; switched on first by DamageHeroComponent they
/// showed a frame at the size the last attack left them, known differences row 88). Applied as before if the object is
/// still off after Window while the scene host's damager still says on (an on no replay carries: a clip's event, code,
/// another FSM).
/// </summary>
internal static class SwitchOnWait {
    // (NOTES 2156, 2182) only the safety: a marked on whose replay never came is a lost replay, applied with a fault line.
    // 0.5 s: a replay whose first datagram is lost is resent once unacked for 2 x RTT, at least 0.2 s
    // (RttTracker.MaximumExpectedRtt), so it lands about 0.26 s after the drop at lag 50; a second loss reaches the cap
    public const float Window = 0.5f;

    // (the project, question b) the hold itself: over arrival order and jitter (no on-time replay waited in 96
    // rows) and over blade_size's held fixture (0.1 s); a later replay is a lost datagram's resend, and the box is shown
    // before it at the size it has rather than hidden for about 0.26 s
    public const float HoldS = 0.15f;

    private static readonly System.Collections.Generic.HashSet<int> Arrivals = new();

    // how many boxes watch for a late replay now (shown before it); arrivals are kept only while some do
    private static int _watching;

    internal enum Act { Apply, Wait, Fallback }

    /// <summary>What a damager update that says on (or off) does to a copy's object: on, the object off and a replay
    /// carrying its switch-on, it waits until HoldS, then falls back to the switch-on; anything else applies.</summary>
    public static Act Decide(bool on, bool copyOn, bool replayCarries, float waited) =>
        !on || copyOn || !replayCarries || !WaitsForReplay() ? Act.Apply
        : waited >= HoldS ? Act.Fallback : Act.Wait;

    /// <summary>(NOTES 2156) The copy's call: a damager update's box with the scene host's mark.</summary>
    public static Act DecideFor(bool on, bool marked, bool copyOn, float waited) => Decide(on, copyOn, marked, waited);

    /// <summary>(NOTES 2156) The scene host's game: a box's on is marked when a sent replay brought it.</summary>
    public static bool Marks(bool wasOn, bool on, bool replayed) => !wasOn && on && replayed;

    /// <summary>(NOTES 2182) The cap's fault line: a marked on whose replay never came.</summary>
    public static string FaultLine(string box, string owner, float waited, string sources, string states, int frame) =>
        $"(coop) damager on not carried by a replay: {box} of {owner}, after {waited:0.000} s, replayed by {sources}, " +
        $"states {states}, frame {frame}";

    /// <summary>(sweep A) Whether a marked on waits: only for a replay this game can apply, one of its hooked switch-ons
    /// resolving to the box; with none (the Song Knight's WindSlash Hit: its action's target is set by the scene host's
    /// own FSM run) it comes on at once, as before the mark.</summary>
    public static bool MarkHolds(bool marked, bool replayable) => marked && (replayable || !WaitsOnlyForASource());

    /// <summary>(sweep A) A marked wait the scene host's off ended: the box was never shown in this game.</summary>
    public static string NeverShownLine(string box, string owner, float waited, string sources, int frame) =>
        $"(coop) damager on never shown: {box} of {owner}, its on ended by an off after {waited:0.000} s, replayed by " +
        $"{sources}, frame {frame}";

    /// <summary>Not inlined: the sweep's twin skips it (--skip ...SwitchOnWait.WaitsOnlyForASource), which gives false:
    /// every marked on waits, the Song Knight's WindSlash Hit never shown.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsOnlyForASource() => true;

    /// <summary>A box shown before its replay: the replay counts as lost once none came by Window.</summary>
    public static bool Lost(float pending) => pending >= Window;

    /// <summary>A replay switched this object (instance id) on in this game: kept only while a box watches.</summary>
    public static void NoteArrival(int id) {
        if (_watching > 0) Arrivals.Add(id);
    }

    /// <summary>A box starts (true) or stops watching for its late replay; the last to stop empties the set.</summary>
    public static void Watch(bool on) {
        _watching = System.Math.Max(0, _watching + (on ? 1 : -1));
        if (_watching == 0) Arrivals.Clear();
    }

    /// <summary>How many arrivals are kept (the tests).</summary>
    public static int ArrivalsHeld => Arrivals.Count;

    /// <summary>Whether a replay switched this object on since the last take; taken once.</summary>
    public static bool TakeArrival(int id) => Arrivals.Remove(id);

    /// <summary>Not inlined: the blade_size twin skips it, which gives false, the switch-on at once as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsForReplay() => true;
}
