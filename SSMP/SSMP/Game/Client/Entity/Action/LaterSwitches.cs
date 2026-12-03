using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.5.1 enemies B) Whether a copy's pending reset of an object (an ActivateGameObject with resetOnExit, run when
/// the scene host's FSM leaves its state) runs before a switch of the same object replayed for another state of that
/// FSM. A copy gets the host's states in samples and can miss short ones, so a later state's switch can reach it while
/// it still holds the host in the earlier state; the state change after it then ran the earlier state's reset and
/// switched off the object the later switch had just switched on. The Unravelled's Charge turns Charge Collider on, and
/// Wall Slam (two states later) on again for 0.5 s: in the friend's game the box ended about 0.43 s early in 5 of 17
/// and 9 of 17 charges (conductor_charge; the trace run 2026-12-01_122437-sweep-pair2). In the host's game the earlier
/// state's reset always comes before the later switch, so the copy runs it then. Unity-free, so it is tested without the
/// game.
/// </summary>
internal static class LaterSwitches {
    /// <summary>Whether a pending reset (its state, its object) runs now, before a switch replayed for a state of the same
    /// FSM sets that object.</summary>
    public static bool RunsFirst(string resetState, object resetTarget, string switchState, object switchTarget) =>
        RunsEarlyResets() && resetState != switchState && Equals(resetTarget, switchTarget);

    /// <summary>The switch the twin skips (a skipped bool method returns false): the reset waits for the state change.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool RunsEarlyResets() => true;
}
