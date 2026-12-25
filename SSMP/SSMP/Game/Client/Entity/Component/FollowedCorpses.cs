namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) The corpses that follow the scene host's until they are switched off, through their enemy's thrown component. A
/// Dock Bomber's rolls on after it lands, by each game's own physics, and its gas went off where it stopped, 0.6 to 1.2
/// units from the host's. (0.7.2) The Brood Mother's small flies' flies on for a second and then bursts, with a hit box:
/// both games start it in one place at one speed, but each bounced it off the walls and the ceiling itself, and the two
/// bursts came up to 11.5 units apart. Unity-free, so it is tested without the game.
/// </summary>
internal static class FollowedCorpses {
    /// <summary>Whether a corpse of this name follows the scene host's.</summary>
    public static bool Has(string corpse) => corpse.Replace("(Clone)", "").Trim() is "Corpse Dock Bomber" or "Corpse Slab Fly BabyExploder";

    /// <summary>Whether an enemy needs a thrown component for its corpse alone: it spawns nothing itself.</summary>
    public static bool NeedsThrown(string enemy) => enemy.StartsWith("Slab Fly Small Fresh");
}
