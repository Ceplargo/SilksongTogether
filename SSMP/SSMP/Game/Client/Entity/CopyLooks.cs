namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3) A copy's FSMs that only move its looks. A copy's FSMs are off: SSMP plays the scene host's actions on it.
/// The Blue Whale's mouth and tendrils (Bit Animator) and what keeps her splashes under her (Effects Follow) are made of
/// actions SSMP sends none of, so on the copy she would never open her mouth. They hurt nobody and pick nothing that
/// matters, so the copy runs its own. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class CopyLooks {
    /// <summary>Whether this kind's copy runs that FSM itself.</summary>
    public static bool Runs(EntityType type, string fsm) =>
        type == EntityType.BlueWhale && fsm is "Bit Animator" or "Effects Follow";

    /// <summary>
    /// (0.7.3) Whether an AnimatorPlay on that object goes to the copies. The Blue Whale's water burst: switched on for the
    /// friend but never told what to play, it ran its slow first clip, its splash 1.7 to 2.2 s late (NOTES 3741).
    /// Silk behind Lost Lace, whom Lost Lace's FSM poses: she hung on where the scene host's had fallen (NOTES 3746).
    /// shortcut: these two alone; other enemies' (Tar Slug, Swamp Barnacle) when a run shows one of them wrong.
    /// </summary>
    public static bool PlaysAnimator(string target) => target is "Blue Whale Water Burst" or "Abyss_Cocoon_Silk";
}
