namespace BossRule;

/// <summary>
/// (0.7.3) When a saltspore set off in another game is set off here too (<see cref="SporeFollow"/>). A spore grows back
/// 3 to 4 s after it burst, drawn by each game: the player standing in it sets it off again as soon as their own has
/// grown back, up to a second before this game's. Unity-free, so it is tested without the game.
/// </summary>
internal static class SporeRule {
    /// <summary>A spore set off here this long ago has burst (its waits and antic take 1.15 s at most) and is growing
    /// back; one set off again in the other game was set off at least 3.75 s before.</summary>
    public const float BurstS = 2f;

    /// <summary>Whether a told spore starts here: it waits here, or it burst already and is growing back. Not one set off
    /// here a moment ago: that is the same burst (both players at it, or its neighbour woke it in both games).</summary>
    public static bool Starts(bool triggered, float sinceS) => !triggered || sinceS >= BurstS;
}
