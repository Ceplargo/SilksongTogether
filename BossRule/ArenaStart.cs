namespace BossRule;

/// <summary>
/// (coop) Whether a game starts its own ordinary wave arena because another game in the room started it (ArenaStarts;
/// the owner, 2026-11-20: an ordinary arena starts on every screen at once). Unity-free, so it is tested without the game.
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
}
