using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.2, NOTES 3462) Garmond to talk to, beaten in his spar (Defeated NPC) or after a fight he helped in (Victory NPC):
/// which objects are him, and what of their script a copy leaves out. Unity-free for the tests.
/// </summary>
internal static class StartleRule {
    public const string Body = "Garmond Fighter", Copy = Body + "(Clone)", Fsm = "Dialogue", Waits = "Idle", Startled = "STARTLE";

    /// <summary>Whether this child of this body is him to talk to, the room's own or SSMP's copy.</summary>
    public static bool Is(string? body, string npc) =>
        body is Body or Copy && npc is ("Defeated NPC" or "Victory NPC");

    /// <summary>Whether a copy's script leaves this action out: it waits for a clip it plays on the body, and a copy's
    /// body plays only what the room's game sends, so that wait never ended (his talk stayed off for good; the Pirate Captain's too, 0.7.3).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]  // probe_captain+waits skips it
    public static bool LeavesOut(string? body, string action) =>
        body != null && body.EndsWith("(Clone)") && action is ("Tk2dPlayAnimationWait" or "Tk2dPlayAnimationWithEvents");
}
