using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.5 enemies B) An enemy's copy ignores the game's saved deaths (its HealthManager's ignorePersistence), as the
/// game's own BattleWave sets it on each of its wave's enemies, so an arena that saves no win runs again with them. A copy
/// sits at the room's root, outside its wave, so the game never set it there: its PersistentBoolItem, saved under its own
/// name ("Song Creeper (1)(Clone)"), stored its death, and at the next entry its HealthManager read it, set itself dead
/// and turned itself off, so the friend's game had no copy of the host's live enemy (Ward_09's Sherma Rescue arena, the
/// cases after "both in"). A copy's life is the scene host's, sent by SSMP. Unity-free, so it is tested without the game.
/// </summary>
internal static class CopySaves {
    /// <summary>Not inlined: its check's twin skips it, which gives false (the copy's saved death read, as before 0.5).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Ignored() => true;

    /// <summary>
    /// (coop, 0.7.3) Whether the game's own enemy ignores its saved death too: one anywhere inside a battle's wave.
    /// BattleWave sets it on its direct children only, and Bay_Fort_04's pirates sleep in hammocks, the wave's children.
    /// The game alone forgets such a death as the save is loaded again; in co-op the shared save held it when a friend
    /// quit in the fight, and the battle, fought again without that pirate, never ended. A death the game keeps for good
    /// (not semi-persistent) stays. Not inlined: probe_battle_again's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool IgnoredInWave(bool semi, bool inWave) => semi && inWave;
}
