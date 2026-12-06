using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.6 enemies B) The FSM action RandomlyFlipScale turns its object's x scale at random (50/50) as its state
/// starts. A copy runs no FSM, and SSMP replayed no RandomlyFlipScale, so the other games kept their own sign: the
/// Clover Dancers' "Clover Tornado" flips Tornado_Spin, and the spinner orbited the other way in about half the
/// tornadoes in the friend's game (its pieces 6 to 9 units apart 1 s on, NOTES 1098). The scene host's sign is sent.
/// </summary>
internal static class FlipFollow {
    /// <summary>The copy's x scale with the scene host's sign: its own size kept, so only the flip is taken.</summary>
    public static float Took(float own, float sent) => (sent < 0f) == (own < 0f) ? own : -own;

    /// <summary>The switch the twin turns off (a skipped bool method returns false): no flip is sent, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Takes() => true;
}
