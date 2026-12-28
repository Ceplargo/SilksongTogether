namespace BossRule;

/// <summary>(0.7.3, NOTES 3682) Which players have walked on from Bay_Armada's submersible.</summary>
internal static class SubLeaveRule {
    /// <summary>Whether a player at (x, y) has walked on: in the Leave Trigger or past it. Before it: not (again).
    /// Below it, or in the sea, where the drowned drift past the submersible: as they were.</summary>
    public static bool On(float x, float y, float left, float right, float bottom, float sea, bool was) =>
        x > right || x >= left && y >= bottom || was && (x >= left || y < sea);
}
