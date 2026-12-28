using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

internal static class EntitySpawnRules {
    internal static string? PrefabName(EntityType type) => type switch {
        EntityType.GrassBall => "Grass Ball",
        EntityType.WoodWasp when SpawnsHiveWasps() => "Shellwood Wasp",
        EntityType.Lampbearer when SpawnsScrollkeeperBuddies() => "Lightbearer",
        EntityType.Clawmaiden when SpawnsCalledHandmaidens() => "Song Handmaiden",
        EntityType.Gloomsac when SpawnsHatchedGloomflies() => "Gloomfly",
        EntityType.Wraith when SpawnsMazeWraiths() => "Wraith",
        EntityType.SongAutomatonTiny when SpawnsTinies() => "Song Automaton Tiny",
        // (0.7.3) the jelly a Pirate Hulk throws and the one an egg hatches, both from the pool
        EntityType.BayJellyTinyRecycle when SpawnsJellies() => "Bay Jelly Tiny Recycle Variant",
        EntityType.BayJellyTinyEgg when SpawnsJellies() => "Bay Jelly Tiny EggHatch Variant",
        EntityType.BayGullSummoned => "Bay Gull Small Summon Variant",
        _ => null
    };

    internal static bool WaitsForSceneRole(EntityType type, bool roleKnown) =>
        !roleKnown && (type == EntityType.WoodWasp && SpawnsHiveWasps() ||
                       type == EntityType.Lampbearer && SpawnsScrollkeeperBuddies() ||
                       type == EntityType.Clawmaiden && SpawnsCalledHandmaidens() ||
                       type == EntityType.Gloomsac && SpawnsHatchedGloomflies() ||
                       type == EntityType.Wraith && SpawnsMazeWraiths() ||
                       type == EntityType.SongAutomatonTiny && SpawnsTinies());

    /// <summary>
    /// (coop, 0.6 enemies A) Whether a spawned object of this type goes to the other games as an entity spawn: a
    /// Lightbearer only as its prefab's own clone, the Scrollkeeper's buddy ("Lightbearer(Clone)"), never its globe
    /// ("Lightbearer Globe Projectile", whose name holds the entry's), which stays the fling FlungThrows follows.
    /// </summary>
    internal static bool SpawnsObject(EntityType type, string name, string? maker = null, bool letOut = false) => type switch {
        EntityType.Lampbearer => name == "Lightbearer(Clone)",
        // (0.7.1 hits) the called Song Handmaiden herself, never the SpriteCache her caller makes beside her
        EntityType.Clawmaiden => name == "Song Handmaiden(Clone)",
        // (0.7.3) the ones the maze makes, never one placed in a room (Dust_Maze_01's)
        EntityType.Wraith => name == "Wraith(Clone)",
        // (0.7.1 looks) a cocoon's own fly: the cocoon's name matches the fly's entry too, and a Gloom Beast's flies wait
        // in a folder for its Hatch, which a registration as they are made lets out at once (gloomfly_hatch, Abyss_02b)
        // (0.7.2) unless the Hatch has just let that one out
        EntityType.Gloomsac => name == "Gloomfly(Clone)" && (letOut || maker?.StartsWith("Gloomfly Cocoon") == true),
        _ => true
    };

    /// <summary>
    /// (coop, 0.6 enemies A) Whether the other games build this spawn as the game does, by Instantiate (CreateObject:
    /// the hive's wasps, the Scrollkeeper's buddy), not from the pool.
    /// </summary>
    internal static bool Instantiates(EntityType type) =>
        type is EntityType.WoodWasp or EntityType.Lampbearer or EntityType.Clawmaiden or EntityType.Gloomsac or EntityType.Wraith or
            EntityType.SongAutomatonTiny;

    /// <summary>
    /// (coop, 0.7.3) Whether an init state run for a copy, or at a takeover, leaves this prefab unmade: the Song Pilgrim
    /// Maestro's Init makes his Tinies, and run for his copy it made three more in each game, linked to nobody, which hung
    /// where he had stood (NOTES 3624). They come as the scene host's spawns.
    /// </summary>
    internal static bool OnlyRunnerMakes(string? prefab) => prefab == "Song Automaton Tiny" && SpawnsTinies();

    /// <summary>(coop, 0.7.3) The switch of the Maestro's Tinies as spawns. Not inlined: maestro_tinies' twin skips it, which
    /// gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsTinies() => true;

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
    /// (coop, 0.7.3) A Pirate Hulk's Jelly Fire throws three tiny jellies from the pool, and each homes on a hero by
    /// itself: as no spawn the other games could build, theirs would be the copied action's own, each on its own way.
    /// Not inlined: a --skip of it gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsJellies() => true;

    /// <summary>
    /// (coop, 0.7.1 hits) A Song Handmaiden made by her caller's call FSM (a Song Reed's, a Song Pilgrim's, the Maestro's:
    /// CreateObject in Wait, parked at (-100, 0) when the room loads, and in Call) goes to the other games as an entity
    /// spawn, held until the room role is known like the hive's wasps. She was no spawn they could build, so each game's
    /// copy of the caller made its own from the copied action, and a player who came in after she was made never got
    /// her: in Song_03, taken over and the host back, the host's game had no Handmaiden while she flew and slashed in the
    /// friend's (probe_handmaiden_call, 2 of 2; the takeover pass's "gone 0.00 s in" rows in Song_03, Song_17 and
    /// Hang_13; NOTES 3141). Not inlined: a --skip of it gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsCalledHandmaidens() => true;

    /// <summary>
    /// (coop, 0.7.1 looks) A Gloomfly's cocoon makes its flies in Init, switched off, and Break switches them on. A fly
    /// was no spawn the other games could build, and a switch-on of a registered enemy is never sent (it is the enemy's
    /// own to send), so a hatched fly was in the room runner's game alone: the others saw the cocoon break and nothing
    /// come out (gloomfly_hatch, Abyss_05, both entry orders). Not inlined: its twin skips it, which gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsHatchedGloomflies() => true;

    /// <summary>
    /// (coop, 0.4) A startup spawn held until the scene role is known is registered by the scene host frames after its
    /// FSM ran: a hive wasp's Init had gone on to Idle, and the host sends only what changes after registration, so the
    /// other games kept their own copy's Init. Taken over there, Shellwood_01's, 02's and 26's spawned wasps sat in Init
    /// and never moved (the takeover pass, 2026-11-16; CoopQA snapshots). Its whole FSM, state and variables, is sent
    /// with its next update. Not inlined: takeover_rooms' twin skips it, which gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SendsHeldSpawnWhole() => true;

    /// <summary>
    /// (coop, 0.7.2) A Gloom Beast makes four Gloomflies as its room loads and keeps them in its Hatchlings folder; its
    /// Hatch 1 and 2 each send one HATCH, and a dead one goes back to the folder for a later Hatch. None was ever told, so
    /// each fly it let out was in the room runner's game alone (Abyss_02b in a real fight, both orders, up to four to
    /// none; NOTES 3418). Whether this word of the maker's lets a fly out: that fly then goes to the other games as an
    /// entity spawn (Entity.LetFlyOut), for one life, and its Beast gets a new one (CountsFlies).
    /// </summary>
    internal static bool LetsFlyOut(EntityType maker, string state, string word) =>
        maker == EntityType.GargantGloom && word == "HATCH" && state.StartsWith("Hatch ") && SendsLetOutFlies();

    /// <summary>(coop, 0.7.2) The switch of LetsFlyOut. Not inlined: gloomfly_hatch's twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SendsLetOutFlies() => true;

    /// <summary>
    /// (coop, 0.7.2) Whether a Gloom Beast's flies are brought to four, waiting and out together, now: as it is about to
    /// count those that wait (Attack Choice; with fewer than two it does not hatch). One let out does not come back to
    /// the folder, and a Beast a game takes over has none there: its FSM never made any in that game.
    /// </summary>
    internal static bool CountsFlies(EntityType maker, string state) =>
        maker == EntityType.GargantGloom && state == "Attack Choice" && SendsLetOutFlies() && RefillsBeasts();

    /// <summary>(coop, 0.7.2) The switch of CountsFlies. Not inlined: gloomfly_hatch's twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool RefillsBeasts() => true;

    /// <summary>(coop, 0.7.3) The maze's FSM, which makes its Wraiths (Set Wraiths).</summary>
    internal const string MazeFsm = "mist_maze_controller";

    /// <summary>
    /// (coop, 0.7.3) Whether the room itself makes this spawn, no enemy: its maker has no registry entry and no copy.
    /// </summary>
    internal static bool MadeByRoom(EntityType type) => type == EntityType.Wraith;

    /// <summary>
    /// (coop, 0.7.3) The Mist's maze makes its Wraiths some frames after the room's scan, as many as its own player's
    /// right doors ask for (CorrectMazeDoorsEntered, each player's own). No game told another: each fought Wraiths the
    /// other did not see, or had none (Dust_Maze_08: 0 for the host, 2 for the friend; NOTES 3576). The scene host's now
    /// go to the other games as entity spawns, and theirs go. Not inlined: a --skip of it gives false.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SpawnsMazeWraiths() => true;

    /// <summary>(coop, 0.7.2) How many of a Gloom Beast's four flies wait in its folder while this many are out.</summary>
    internal static int WaitingFlies(int flying) => System.Math.Max(0, 4 - flying);

    /// <summary>(coop, 0.7.2) Whether a let out fly is still out, by its Control's state and its health's death.</summary>
    internal static bool FlyIsOut(string state, bool dead) => !dead && state is not ("End" or "Leave");

    /// <summary>
    /// (coop, 0.7.2) A fly is registered in the middle of its Hatch Out: switched off and on again, as a registration
    /// does, its FSM would start over and lose the throw. One not running yet (a cocoon's, a copy's original) is as before.
    /// </summary>
    internal static bool RegistersRunning(EntityType type, string state) => type == EntityType.Gloomsac && state != "";
}
