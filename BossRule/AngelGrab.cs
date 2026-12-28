using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.3) The Blue Angel's lens grab (Bay_Cave_10). A caught hero is taken to a stage far above the arena, at (50, 100), by
/// the room's Grab Cutscene Control in its own game, hidden, its camera with it; there Kill Hero takes the last mask and
/// leaves the rest to the death. A downed player has none: the body lay on the stage, out of a friend's reach, the hero
/// unseen, and she stood in Grab Wait for good (NOTES 3363). Unity-free.
/// </summary>
internal static class AngelGrab {
    public const string Scene = "Grab Cutscene Control", Release = "Release Hero", Ended = "GRAB HERO END";
    public const string Boss = "Blue Angel";
    private static readonly int Caught = "HORNET CAUGHT".GetHashCode();  // EventRegister knows events by their hash

    /// <summary>
    /// Whether this FSM's state holds the hero: the killing step, which has no way on, or a step before it. A hit whose
    /// knockback ends within the catch leaves the hero open again, and a second one can take the last mask there; the
    /// grab went on with the body, and she stood in Grab Wait for good (NOTES 3744). Release Hero ends each.
    /// </summary>
    public static bool Holds(string objectName, string? state) =>
        objectName == Scene && (state == "Kill Hero" || (EndsEarly() && state is "Catch Effect" or "Grab" or "Damage Cutscene" or "Deal Damage"));

    [MethodImpl(MethodImplOptions.NoInlining)]  // angel_grab's twin +early skips it
    public static bool EndsEarly() => true;

    /// <summary>Whether an event of the room is not heard: her lens touches a player who lies down.</summary>
    public static bool Refuses(int eventHash, bool down) => down && eventHash == Caught;

    /// <summary>Whether she waits for a hold that runs in no game: her player quit, or her game took the room over.</summary>
    public static bool WaitsForNobody(string? bossState, string? sceneState) =>
        bossState == "Grab Wait" && sceneState == "Idle";
}
