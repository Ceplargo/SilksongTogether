using System;

namespace BossRule;

/// <summary>
/// Boss health from the host's boss settings: more for each extra player at the fight's start, or a fixed percent.
/// Phase switch points scale with the health, so phases come at the same share of it. Unity-free.
/// </summary>
internal static class BossScaling {
    /// <summary>
    /// <c>fixedPercent / 100</c> when it is above 0, otherwise <c>1 + perPlayerPercent / 100 * (players - 1)</c>;
    /// never below a tenth.
    /// </summary>
    public static float Multiplier(int playersAtStart, int perPlayerPercent, int fixedPercent) {
        var multiplier = fixedPercent > 0
            ? fixedPercent / 100f
            : 1f + perPlayerPercent / 100f * (playersAtStart - 1);
        return Math.Max(multiplier, 0.1f);
    }

    /// <summary>
    /// The base health times the multiplier, to the nearest whole number, at least 1.
    /// </summary>
    public static int ScaleHp(int baseHp, float multiplier) =>
        Math.Max(1, (int) Math.Round(baseHp * multiplier, MidpointRounding.AwayFromZero));

    public static float ScaleThreshold(float value, float multiplier) => value * multiplier;

    /// <summary>
    /// (0.7.2) What the game multiplied a void-taken body's health by as it loaded (an Act 3 save's
    /// <c>BlackThreadState.SetupThreaded</c>): 2, or the body's own number (Garmond's 1); 1 for a body not void-taken.
    /// </summary>
    public static float ThreadedMultiplier(bool threaded, bool useCustom, float custom) =>
        !threaded ? 1f : useCustom ? custom : 2f;

    /// <summary>
    /// A body's health for the fight: its base times the game's own void-taken multiplier (floored, as the game does),
    /// times the players'.
    /// </summary>
    public static int BodyHp(int baseHp, float multiplier, float threaded) =>
        ScaleHp((int) Math.Floor(baseHp * threaded), multiplier);

    /// <summary>
    /// A switch point for the fight: its base value times the players' multiplier, and the game's own void-taken one
    /// where the boss's FSM reads it from the health the game has multiplied (bosses.json's "threaded").
    /// </summary>
    public static float ScaleThreshold(float value, float multiplier, float threaded, bool followsThreaded) =>
        ScaleThreshold(value, followsThreaded ? multiplier * threaded : multiplier);
}
