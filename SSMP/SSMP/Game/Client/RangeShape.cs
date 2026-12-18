using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 update) Which alert-range colliders SSMP's range test must check by their real shape. A collider's bounds
/// are its shape only for a BoxCollider2D on the axes; for any other kind (Moorwing's Escape Range is two
/// PolygonCollider2Ds) or a turned box, a player inside the bounds can be outside the shape, where the game's own trigger
/// does not see it (Greymoor_05, 0.7 looks runs 223409, 223620 and 223733). Unity-free, so it is tested without the game.
/// </summary>
internal static class RangeShape {
    /// <summary>
    /// Whether a range collider's bounds are its shape: a box (BoxCollider2D) at a world angle that is a multiple of 90.
    /// </summary>
    internal static bool IsPlainBox(bool isBox, float angleZ) {
        var turn = (angleZ % 90f + 90f) % 90f;
        return isBox && (turn < 0.01f || turn > 89.99f);
    }

    /// <summary>
    /// The switch range_shape's twin turns off (a skipped bool method returns false): a player is then inside a range when
    /// its box meets the range collider's box, as before 0.7.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool TestsRealShape() => true;
}
