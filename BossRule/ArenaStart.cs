namespace BossRule;

/// <summary>
/// (coop) Whether a game starts its own ordinary wave arena because another game in the room started it (ArenaStarts;
/// 2026-11-20: an ordinary arena starts on every screen at once). Unity-free, so it is tested without the game.
/// </summary>
internal static class ArenaStart {
    /// <summary>A follow message's state that is an arena's start: "Arena Started: " and the arena's path.</summary>
    public const string Prefix = "Arena Started: ";

    /// <summary>
    /// Follow another game's start: this game is in that room, the arena is an ordinary one (the boss catalog's starts
    /// are StartGate's), and here it has neither started nor been won.
    /// </summary>
    public static bool Follows(bool sameRoom, bool catalogRoom, bool started, bool completed) =>
        sameRoom && !catalogRoom && !started && !completed;

    /// <summary>
    /// The room an arena is in: its own scene, or the room whose additive scene holds it (Hang_04's Battle Scene is in
    /// Hang_04_boss). Named by its scene, its start went to a room nobody was in, and the friend who walked in alone was
    /// shut in with no fight to win (0.5 World B, 5b's arena pass: Hang_04 "friend alone").
    /// </summary>
    public static string RoomOf(string battleScene, string? here) =>
        here != null && battleScene.StartsWith(here + "_", System.StringComparison.Ordinal) ? here : battleScene;

    /// <summary>
    /// (0.7.1 hits, S31) A hero walking into an arena's Start Range, an object whose own FSM plays the fight's intro and
    /// then starts the arena (the Heavy Sentry's, Hang_04; the only one in the room dumps): ArenaHold holds this step.
    /// </summary>
    public static bool IsRangeWalkIn(string objectName, string state, string? fsmEvent) =>
        fsmEvent == "ENTER" && state == "Idle" && objectName == "Start Range";

    /// <summary>
    /// (0.7.1 looks) A Start Range walk-in once its arena is won is spent, in a session: the game whose start was
    /// another's copy never walked in, so its range stayed in Idle, and a walk-in after the win played the intro and
    /// started the won arena again, its gates shut 9.7 s (Hang_04's late friend, NOTES 3059). The game alone's range has
    /// fired by then, so it is left as it is.
    /// </summary>
    public static bool RangeSpent(bool inSession, bool completed) => inSession && completed;

    /// <summary>
    /// (0.7.1 looks) Whether a game that follows a fight starts the boss's arena at once (StartGate.FollowStart), not
    /// waiting for its start FSM: yes but in a room whose start FSM, sent its start event, plays an intro and then
    /// starts the arena itself. The Crow Court's Battle Start roars first: started at once, the follower's first wave
    /// came out 8.6 s before the lead's (2026-12-21_010931-world-pair2, NOTES 3103). Bone_East_25's guard is SSMP's
    /// copy, whose FSM never wakes, so its arena needs the start (0.4 world 3b A).
    /// </summary>
    public static bool FollowerStartsArena(string scene) => scene != "Room_CrowCourt_02";
}
