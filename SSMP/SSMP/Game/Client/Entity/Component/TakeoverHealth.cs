using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds A) The health an enemy's hidden original holds while this game follows its room's runner, for when
/// this game takes the room over. This player's own hit lowered only the copy and was sent; the original took a health
/// only from another game's change, so each hit landed here since the last of those came back at the takeover (Dock_03's
/// Dock Flyer Amb: 22 after the friend's hit, 30 in the friend's game once the host had left). Unity-free, so it is
/// tested without the game.
/// </summary>
internal static class TakeoverHealth {
    /// <summary>The original's health once its copy's has fallen here: the copy's own health, not the fall taken off
    /// again, as a change from another game in the same frame already gave the original both.</summary>
    public static int OriginalAfter(int original, int copy) => TakesCopysDrop() ? copy : original;

    /// <summary>Whether a taken-over enemy dies at the takeover: a hit that killed it was sent or shown here, and the old
    /// runner's death for it never came, as that player left first.</summary>
    public static bool Dies(bool killPending, int hp, bool originalDead, bool originalOut) =>
        killPending && hp <= 0 && !originalDead && originalOut && DiesOfSentKill();

    /// <summary>(0.7.1 hits) Whether a damage tag on this game's copy moves to the original at a takeover
    /// (HealthManagerComponent.MoveTicks): one with hits left, as a poison. One with none lasts while its source touches
    /// the copy.</summary>
    public static bool MovesTag(int hitsLeft) => hitsLeft > 0;

    /// <summary>(0.7.3) The health epoch of a game that comes into a room, once it has the enemy's health the server kept
    /// (its last change): the room's own, which that change can be older than. Taken from the change, a player who came
    /// back after the room had changed hands hit a wounded enemy for nothing: the other game dropped each hit as older,
    /// until that player hit it too (Bay_05's Blade Spider, dead in the friend's game alone).</summary>
    public static uint SnapshotEpoch(uint room, uint snapshot) => SnapshotKeepsEpoch() ? System.Math.Max(room, snapshot) : snapshot;

    /// <summary>Not inlined: takeover_health+return skips it, which gives false (the kept change's epoch, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SnapshotKeepsEpoch() => true;

    /// <summary>Not inlined: takeover_health's twin skips it, which gives false (the original keeps its own, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesCopysDrop() => true;

    /// <summary>Not inlined: takeover_health+kill skips it, which gives false (left alive at 0 or less).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DiesOfSentKill() => true;
}
