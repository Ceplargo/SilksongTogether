using System;

namespace BossRule;

/// <summary>
/// (0.7.3) Which vine grows from one of the Blue Whale's nine vine parents (Bay_Island_Basement, Grow Regular and Grow Alt).
/// Each game drew it itself (GetRandomChild), so a vine that hurt stood on one screen only. Drawn by the parent's name and
/// place, which SSMP has made the scene host's before the state is entered (GivenStates.PlaceRows). Unity-free.
/// </summary>
internal static class VineDraws {
    private const string Parent = "Lifeblood Vines Parent";

    /// <summary>The child to take, or null: the game's own draw.</summary>
    public static int? Pick(string name, float x, int count) =>
        count > 0 && name.StartsWith(Parent, StringComparison.Ordinal)
            ? (int) ((uint) SmashRule.PieceSeed("vine", name + "/" + (int) Math.Round(x * 10f)) % (uint) count)
            : null;

    /// <summary>
    /// Which of its four clips one of her 16 tendrils plays at an idle, a roar or an attack (Bit Animator), or null. Each
    /// game drew it itself, so three tendrils in four moved another way on the other screen.
    /// </summary>
    public static int? Clip(string tendril, string state, int count) =>
        count > 0 && tendril.StartsWith("Blue Whale Tendril", StringComparison.Ordinal)
            ? (int) ((uint) SmashRule.PieceSeed("tendril", tendril + "/" + state) % (uint) count)
            : null;

    /// <summary>
    /// The event her Heatseeker Antic sends her mouth, from the last one and what her tendrils do now. Her Control
    /// works it out in the room's own game only (ConvertBoolToString), so a copy sent her mouth no name and it stayed shut
    /// through the attack. White casts are her second phase's, which opens with one (P2 Roar End, Charge Down).
    /// </summary>
    public static string CastEvent(string state, string last) =>
        state == "Cast W Tendril" ? "CAST WHITE" : last == "" ? "CAST" : last;
}
