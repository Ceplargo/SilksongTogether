using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

internal static class EntitySpawnRules {
    internal static string? PrefabName(EntityType type) => type switch {
        EntityType.GrassBall => "Grass Ball",
        EntityType.WoodWasp when SpawnsHiveWasps() => "Shellwood Wasp",
        EntityType.Lampbearer when SpawnsScrollkeeperBuddies() => "Lightbearer",
        _ => null
    };

    internal static bool WaitsForSceneRole(EntityType type, bool roleKnown) =>
        !roleKnown && (type == EntityType.WoodWasp && SpawnsHiveWasps() ||
                       type == EntityType.Lampbearer && SpawnsScrollkeeperBuddies());

    /// <summary>
    /// (coop, 0.6 enemies A) Whether a spawned object of this type goes to the other games as an entity spawn: a
    /// Lightbearer only as its prefab's own clone, the Scrollkeeper's buddy ("Lightbearer(Clone)"), never its globe
    /// ("Lightbearer Globe Projectile", whose name holds the entry's), which stays the fling FlungThrows follows.
    /// </summary>
    internal static bool SpawnsObject(EntityType type, string name) =>
        type != EntityType.Lampbearer || name == "Lightbearer(Clone)";

    /// <summary>
    /// (coop, 0.6 enemies A) Whether the other games build this spawn as the game does, by Instantiate (CreateObject:
    /// the hive's wasps, the Scrollkeeper's buddy), not from the pool.
    /// </summary>
    internal static bool Instantiates(EntityType type) => type is EntityType.WoodWasp or EntityType.Lampbearer;

    /// <summary>
    /// (coop, 0.6 enemies A) A Scrollkeeper's Control creates its Lightbearer buddy (CreateObject in Patrol Start, unless
    /// No Buddy) in the scene host's game alone: the other games' copy runs no FSM, and a Lightbearer was no spawn they
    /// could build, so their players had no buddy at all while its whip and globes hurt in the host's game (Library_06,
    /// 2026-12-04_013422-enemies-pair4: the host's hit log 692 samples of its body, 45 of its whip, 66 globes; the
    /// friend's none). Held until the room role is known like the hive's wasps. Not inlined: its twin skips it, which
    /// gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsScrollkeeperBuddies() => true;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsHiveWasps() => true;

    /// <summary>
    /// (coop, 0.4) A startup spawn held until the scene role is known is registered by the scene host frames after its
    /// FSM ran: a hive wasp's Init had gone on to Idle, and the host sends only what changes after registration, so the
    /// other games kept their own copy's Init. Taken over there, Shellwood_01's, 02's and 26's spawned wasps sat in Init
    /// and never moved (the takeover pass, 2026-11-16; CoopQA snapshots). Its whole FSM, state and variables, is sent
    /// with its next update. Not inlined: takeover_rooms' twin skips it, which gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SendsHeldSpawnWhole() => true;
}
