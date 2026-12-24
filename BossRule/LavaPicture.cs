namespace BossRule;

/// <summary>
/// (0.7.1 looks, S19; known differences, 2026-12-17) The Lava Challenge's platform that comes up under a hero back from
/// the lava ("Battle Scene/lava_crumble_plat respawn"): what its own game tells the room, for LavaPlatform's picture of
/// it on the other screens. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class LavaPicture {
    public const string Path = "Battle Scene/lava_crumble_plat respawn", Fsm = "Control", Appear = "Appear", Away = "Away";

    /// <summary>
    /// Whether the platform just came up (true) or went before its time, its hero hurt again (false), from its states a
    /// frame apart; null for nothing to tell: the picture drops by itself, on the platform's own times.
    /// </summary>
    public static bool? Change(string? before, string now) =>
        before == null ? null
        : Up(now) && !Up(before) ? true
        : now == "Appear Setup" && before is not (Away or "Appear Setup") ? false
        : null;

    private static bool Up(string state) => state is Appear or "Idle";

    /// <summary>The room word: whose platform (a username, which may hold "|") and whether it is up.</summary>
    public static string Word(string player, bool up) => player + "|" + (up ? "1" : "0");

    public static (string Player, bool Up)? Parse(string word) =>
        word.EndsWith("|1") || word.EndsWith("|0") ? (word.Substring(0, word.Length - 2), word.EndsWith("1")) : null;
}
