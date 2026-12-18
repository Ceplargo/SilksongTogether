using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits) The Fourth Chorus's lava rocks (Bone_East_08, song_golem): his Punch sends the room's three rock
/// stages (Boss Scene/Lava Rocks/Rocks L, M and R, FSM "FSM", a Drops loop) their drop, and each drops pooled rocks
/// (Rock Pool/SG Lava Rock (n), FSM Control: Dormant, then Drop, then Blow) that hurt. Room objects, not entities: the
/// friend's copy of him sends no drop, so no rock fell there (the host's game 534 to 681 rock samples a forced Punch or
/// Sing, the friend's 0: pair 4, 2026-12-11_002456, 003113 and 003302). Followed as the Skull King's boulders are,
/// resting in Dormant. Unity-free, so it is tested without the game.
/// </summary>
internal static class SongGolemRocks {
    /// <summary>The enemy's name, as ThrownComponent.StageFollowed keys it.</summary>
    public const string Enemy = "song_golem";

    /// <summary>The rock stages' pools under the boss's parent (Boss Scene).</summary>
    public static readonly string[] Pools = [
        "Lava Rocks/Rocks L/Rock Pool", "Lava Rocks/Rocks M/Rock Pool", "Lava Rocks/Rocks R/Rock Pool"
    ];

    /// <summary>
    /// (coop, 0.7 looks, NOTES 2217) The rock stages (Lava Rocks/Rocks L, M and R) under the boss's parent. Her Punch and
    /// Sing send each stage DROP, and its Drops loop picks a random point and a random rock of its pool. Since her copy
    /// finds Boss Scene (HiddenFsms.FollowsGuidHolders) its copied DROP reaches the other game's stages, which then drop
    /// rocks of their own choosing beside the followed ones (the friend's game alone had a rock box 0.47 s before the
    /// host's first rock in 11 of 12 forced Punches, ours e81c885b / SSMP 18fa02f). The follow carries the rocks, so a
    /// copy's event to a stage is not sent.
    /// </summary>
    public static readonly string[] Stages = ["Rocks L", "Rocks M", "Rocks R"];

    /// <summary>The stages' parent under Boss Scene.</summary>
    public const string StagesParent = "Lava Rocks";

    /// <summary>Whether a copy's copied FSM event to this object is sent: not to a rock stage.</summary>
    public static bool Sends(string? parent, string name) =>
        parent != StagesParent || System.Array.IndexOf(Stages, name) < 0 || !FollowOnly();

    /// <summary>The switch a twin skips: a copy's copied event reaches the rock stages again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowOnly() => true;

    /// <summary>A rock's rest state (its Control FSM's, collider off).</summary>
    public const string AtRest = "Dormant";

    /// <summary>
    /// Whether a pool's child is followed: its rocks, not the pool's Dummy objects (an FSM that reparents and waits,
    /// no rest state, so the follow would send it whenever it is on).
    /// </summary>
    public static bool Follows(string pool, string child) =>
        System.Array.IndexOf(Pools, pool) < 0 || child.StartsWith("SG Lava Rock");
}
