namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3; NOTES 3613) The game's OffscreenCleanup switches one of an airship's crew off once it is some screens
/// outside the camera (HazardRespawnRestore: 2 across, 4 up and down). In the game that runs the room it went by that
/// player's camera alone, and the pirate went for the other player in the middle of its fight. Unity-free, so it is
/// tested without the game.
/// </summary>
internal static partial class OffscreenCrew {
    /// <summary>
    /// Whether the enemy is within reach of another player, by the game's own measure with the camera on that player.
    /// dx, dy: from the player to the enemy, in screens; reachX, reachY: the cleanup's distance past a screen's edge.
    /// </summary>
    internal static bool Near(float dx, float dy, float reachX, float reachY) =>
        System.Math.Abs(dx) <= reachX + 0.5f && System.Math.Abs(dy) <= reachY + 0.5f;
}
