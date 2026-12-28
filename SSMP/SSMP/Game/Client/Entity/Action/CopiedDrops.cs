using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.3) The kinds whose picks of their corpse and drops (SetCorpsePrefab, SetGeoDrop, SetShardDrop) go to their
/// copies. A Pirate Bomber that blows itself up leaves another corpse and drops nothing; its copy never ran the picks, so
/// it left the shot-down corpse, with rosaries and shards. A Clam Goomba sets its two pearls the same way. Older kinds that use these actions (the Rosary Thief, the
/// Mites, the bone cocoons) stay as they were. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class CopiedDrops {
    public static bool Copies(EntityType type) => type is EntityType.BayPirateBomber or EntityType.ClamGoomba && CopiesPicks();

    /// <summary>Not inlined: a --skip of it gives false (the copy keeps its own corpse and drops).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CopiesPicks() => true;
}
