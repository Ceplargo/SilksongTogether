using System;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3, NOTES 3794) A followed glob of the Huge Gull's lands once for each landing of the scene host's. Its FSM
/// (Control) bounces at its first landing and bursts at its second. A copy that had just bounced was put back on the
/// ground by the host's word from before the bounce, landed again and burst 0.09 s after its first landing; the host's
/// next words then flew it on, and it burst again (27 bursts to the host's 22). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class GlobLandings {
    /// <summary>Whether a glob in the air came there from a bounce less than OwnBounce.MaxHold ago, which was one off a
    /// wall (<paramref name="wall"/>) or off the ground.</summary>
    private static bool JustBounced(string name, string fsm, string state, string? before, float since, bool wall) =>
        state == "Air" && fsm == "Control" && since <= OwnBounce.MaxHold &&
        name.StartsWith("Bay Gull Glob", StringComparison.Ordinal) &&
        (wall ? before is "Bounce Horizontal" or "Wall Impact" : before is "Bounce Up" or "Ground Impact");

    /// <summary>Whether a copy leaves its own touch out: the next real one is over 0.25 s after a bounce, or the host's
    /// word brings it.</summary>
    public static bool SkipsTouch(string name, string fsm, string state, string? before, float since) =>
        JustBounced(name, fsm, state, before, since, true) || JustBounced(name, fsm, state, before, since, false);

    /// <summary>Whether a copy is not given <paramref name="to"/>: the host's word of the landing it just made itself. A
    /// wall met right after the ground is another touch, and given.</summary>
    public static bool SkipsGiven(string name, string fsm, string state, string? before, float since, string to) =>
        to == "Ground Impact" ? JustBounced(name, fsm, state, before, since, false) :
        to is "Wall Hit L" or "Wall Hit R" or "Wall Impact" && JustBounced(name, fsm, state, before, since, true);
}
