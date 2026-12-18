namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) Other games' copies of the scene host's EnemyBullet (the Black Thread Skull King's Abyss Bullets).
/// A bullet bursts in its own Collision: on terrain, or on the trigger of its own game's hero box (a player's copy has
/// none). One that burst on the scene host's hero as it spawned flew on in the friend's game: its copy, placed on the
/// host's resting bullet each frame and carried off again by its own speed in between, burst only once the host's
/// recycled and let it go, 2.5 s late on a wall, its hurt box live and out of the host's place till then
/// (2026-12-08_131806-sweep-pair2, Bone_15 rematch friend first, the room runner's 40.35 s, the follower's 42.86 s).
/// Now a live copy bursts as soon as the host's bullet has (BurstsNow).
/// </summary>
internal static class BulletFollow {
    /// <summary>Whether a copy bursts now: the host's bullet has burst and the copy has not.</summary>
    public static bool BurstsNow(bool hostBurst, bool copyActive) => Follows() && hostBurst && copyActive;

    /// <summary>The switch the twin skips (a skipped bool method returns false): each copy bursts on its own again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
