using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 sounds A; the owner, 2026-12-09) An enemy's blade-on-stone thunk (DamageHero.OnCollisionEnter2D on
/// terrain spawns Effects.EnemyNailTerrainThunk, which plays sword_terrain_temp) comes from the scene host's game: each
/// game's copy touched stone by its own physics, so the friend's game played the Phantom's Parry Antic thunk where the
/// host's had none (page y, Organ_01). The scene host counts each followed damager's thunks and sends the count with the
/// damager's state (DamageHeroComponent); the other games play one for each the count rose, and their copies make none.
/// Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class ThunkCounts {
    /// <summary>At most this many played for one snapshot (a long gap's count).</summary>
    public const int Most = 3;

    /// <summary>The switch blade_thunks' twin skips: each game's copy thunks on its own, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Sent() => true;

    /// <summary>How many thunks to play for a box whose count was seen (-1: none yet, as after a new scene host) and is
    /// now count (it wraps at 256).</summary>
    public static int ToPlay(int seen, byte count) => seen < 0 ? 0 : System.Math.Min((count - seen) & 0xFF, Most);
}
