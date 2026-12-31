using System;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.3.20) The room objects a player's own game sets off (its hero stands on, lands on, hits or walks under them) and
/// that change the room's terrain or hurt, and how each is set off in another game. Unity-free, so BossRule.Tests
/// compiles it.
/// </summary>
internal static class LocalTraps {
    /// <summary>Each kind: its FSM's name, how its object's name starts, the state it waits in, and each state its setting
    /// off enters with the event that enters it from the waiting state.</summary>
    public static readonly (string Fsm, string Name, string[] Waits, (string State, string Event)[] Sets)[] Kinds = [
        // a hero lands on it (COLLIDE, its checks) or hits it (DAMAGED): it crumbles, breaks and rebuilds
        ("bone_crumble_plat", "bone_plat_", ["Idle", "Check Collision", "Check Collision 2", "Try H Crumble"],
            [("Crumble Antic", "CRUMBLE")]),
        // (0.6) the same FSM on Mount Fay's crumble_plat_peak_small and _tall (Peak_01: probe_timed_solids, NOTES 1056)
        ("bone_crumble_plat", "crumble_plat_", ["Idle", "Check Collision", "Check Collision 2", "Try H Crumble"],
            [("Crumble Antic", "CRUMBLE")]),
        // (0.6) and under the name Control on the tall ones (crumble_plat_peak_tall: Peak_01, Peak_05c, Peak_07)
        ("Control", "crumble_plat_", ["Idle", "Check Collision", "Check Collision 2", "Try H Crumble"],
            [("Crumble Antic", "CRUMBLE")]),
        // (0.3.21) the same platform's FSM under another name: Bone_03's bone_plat_02_crumble (probe_touch_sources);
        // (0.7) and bone_plat_crumble_tall (Bone_East_LavaChallenge, Abyss_09; from the dumps, NOTES 2611)
        ("Control", "bone_plat_", ["Idle", "Check Collision", "Check Collision 2", "Try H Crumble"],
            [("Crumble Antic", "CRUMBLE")]),
        // a hero lands on it (its trigger's LAND) or slashes its chain: it falls and stays down
        ("Control", "Chain Drop Platform", ["Idle"], [("Break Antic", "LAND"), ("Slash Break", "BREAK")]),
        // a floor that collapses under a hero (Bone_01's Battle Scene); its Antic Type passes inside one frame, so a
        // watch sees Idle, then Antic or Antic Metal (0.3.21's probe_collapser)
        ("Control", "Collapser Small", ["Idle"], [("Antic Type", "BREAK"), ("Antic", "BREAK"), ("Antic Metal", "BREAK")]),
        // a boulder a hero's walk or hit drops: it falls and hurts (Impact Damager 2)
        ("Control", "Bone_Boulder", ["Idle", "Shake"], [("Drop Antic", "DROP")]),
        // a wall a hero strikes rumbles and explodes (Bone_07's Explode Sequence)
        ("Control", "explode_wall", ["Idle"], [("Strike", "STRIKE"), ("Set PD", "STRIKE S")]),
        // (0.4 Stage 2's check) a Wind Rock: the same sequence under other names (Idle's STRIKE passes Set PD into
        // Strike inside one frame; STRIKE S is a chain's Rumble S). Struck in one game only, the other stayed whole
        // with the arrived saved value (Bone_East_20's Wind Rock (8), 3 orders; probe_fsm_dump)
        ("Control", "Wind Rock", ["Idle"], [("Set PD", "STRIKE"), ("Strike", "STRIKE"), ("Rumble S", "STRIKE S")]),
        // a deposit each hit wears down until it breaks
        ("Control", "tool_metal_deposit", ["Idle"], [("Hit Register Event", "HIT"), ("Instant Break", "BREAK")]),
        // (0.3.21) a jail door three hits break (Bone_12): its Break lets its Jail Scene's prisoner out. Only the break
        // is told: a hit's Hit Pos Check cancels by the local hero's side, so another game's count could differ
        ("Control", "jail_door", ["Idle", "Hit"], [("Break", "BREAK")]),
        // (0.3.21) Bone_10's Caravan Lech, wounded when its own hero comes back by the Spa Door: its Wounded State puts
        // the Lech away and its Wounded child out. No event leads there from Idle: "@" tells the state, set directly
        ("Dialogue", "Caravan Lech", ["Idle"], [("Wounded State", "@Wounded State")]),
        // (0.4 world Task 8) Hunter's March trap plates: a hero's trigger steps one (Idle, Cam Check, Step), and its
        // Activate Device sends its own device ACTIVATE (a sickle that swings, or a cage that comes down). Set directly:
        // Cam Check cancels a plate out of the other game's camera (Bone_East_17b's and Bone_East_18's)
        ("Control", "Hunter Trap Plate", ["Idle"], [("Step", "@Step")]),
        // (0.4 world Task 8) the cage such a plate brings down, broken by 4 hits: told, so it opens in every game
        ("Control", "Hunter Trap Cage", ["Idle", "Hit"], [("Break", "@Break")]),
        // (0.4 world, 3a A's lag pass) The Marrow's Pilgrim trip wires (Bone_01b, Mosstown_02, Chapel_Wanderer): a
        // hero's trigger box or an enemy snaps one (Idle, Cam Check, Touch, Snap; a hit: Cam Check 2, Snap), and its Snap
        // sends its trap folder TRAP (spikes rise, a boulder drops). Set directly: its Cam Checks cancel a wire out of
        // the other game's camera, and the other player's copy never snaps it
        ("Control", "Pilgrim Trap Wire", ["Idle"], [("Snap", "@Snap")]),
        // (0.7.4) Bilewater's (17 in Shadow_03, _05, _10, _11, _12 and _21; NOTES 2611, 4160): the same, and its Snap fires
        // its folder's stakes or swings its spiked ball
        ("Control", "Swamp Trap Wire", ["Idle"], [("Snap", "@Snap")]),
        // (0.4 world Task 7) Dock_03's ambush: a hero's trigger (Idle's ENTER) explodes its roof and its Bomber Entry
        // wakes its two enemies (probe_t7_gates: the doer's game alone)
        ("Control", "Dock Bomber Ambush", ["Idle"], [("Explode", "ENTER")]),
        // (0.4 world, Task 11's bells) Belltown_04's Drop Bells: Idle's alert range (a player in it, copies too) or a
        // hit (TINKED) drops one into Drop Antic; a copy one game never saw in its range left that game's bell up and
        // the two 8 s cycles out of step. The Bellway arena's DropBell (no space) is its boss's
        ("Control", "Drop Bell", ["Idle"], [("Drop Antic", "DROP")]),
        // (0.4 world, 3b A) the Lava Challenge's floor: one hero's strike explodes it (Strike to Event Register, whose
        // BATTLE FLOOR EXPLODE wakes the Rising Lava); left whole in the other game, its lava never rose nor ended, and
        // its entrance door stayed shut after the win (lavadoorend2-p3)
        ("Control", "explode_floor_battle", ["Idle"], [("Strike", "STRIKE")]),
        // (0.5 enemies B Task 5) Shakra's bell pole (Greymoor_08_mapper, after her final quest): a hit's Send Event
        // sends MAPPER CALL to the register, which brings her in; hit in one game only, she came on that screen alone
        // (NOTES 458). Its Hit's sound, ring flash and shake play in every game, as each hit does in the hitter's
        ("Control", "Mapper Call Pole", ["Idle"], [("Hit", "HIT")]),
        // (0.5 World A, 5a A) Song_10's chain platform breaker: a hit on its Vine sends its Rope Plat CUT (Idle to
        // Fall), the weight falls and its Break sends the Collapser Small below it BREAK, opening the floor. Cut in one
        // game only, the other kept its weight up and its floor shut (the world sweep's Song_10 rows, four orders). Not
        // the other rooms' Rope Plats (Bone_04's, Under_05's, Under_27's barrels): their saved values keep them
        ("Rope Plat", "Chain Platform Breaker", ["Idle"], [("Fall", "CUT")]),
        // (0.7 looks, the known-differences row of 2026-11-29) its Vine's own Vine Cut: Hit then Destroy, which destroys
        // its Sprites, in the cutter's game only, so the other screen kept the cut vine hanging from the falling weight.
        // Its NAIL HIT reads its own game's hero and slash (Check cancels a hero below it), so Destroy is set directly
        ("Vine Cut", "Vine", ["Idle"], [("Destroy", "@Destroy")]),
        // (0.5 World B, 5d) the Dust Maze's spike droppers: Idle's alert range sends FALL, and it falls and lands for
        // good (its Terrain Collider then a solid). Under lag, a copy the other game never saw in range left that
        // game's dropper up (Dust_Maze_08's Level Set (10), the world sweep's lag rows, two of four orders)
        ("Control", "Dust Trap Spike Dropper", ["Idle"], [("Fall Antic", "FALL")]),
        // (0.6 World B, 6a B) the memories' Tilt Plats: a hero's landing sends the plat's memory_ground_plat Control
        // TILT PLAT LANDED, and its Break moves the plat 1000 units away for 2.25 s, then Reform brings it back. In the
        // lander's game only: the other game's stayed Idle, a floor there (Memory_Red's Entry plat: probe_6ab_red_plat)
        ("Control", "memory_ground_plat", ["Idle"], [("Break Antic", "TILT PLAT LANDED")]),
        // (0.7) the lava platforms (Dock_02 and nine more rooms' dumps, 34, one FSM): a hero's landing (COLLIDE) drops
        // it for its Return Time, in the lander's game only, so Dock_02's Bone Circler's body lay on it on one screen
        // and fell into the lava on the other. Its other way out, AWAY, reads a Go Away no room's FSM sets
        ("Control", "lava_crumble_plat", ["Idle"], [("Drop Antic", "COLLIDE")]),
        // (0.7) the mossy ones (Aqueduct_04, Bay_06, Wisp_07 and ten Shadow rooms' dumps, 51): the same FSM. Their
        // child Hero Shover moves its own game's hero only, so it stays each game's own
        ("Control", "moss_crumble_plat", ["Idle"], [("Drop Antic", "COLLIDE")]),
    ];

    /// <summary>(0.3.21) The word a state-told kind ("@") going off in its set state tells the room: the Lech's Wounded
    /// State puts the Lech away in the frame it enters. Null for terrain (a scene unloading takes it off broken).</summary>
    public static string? SeenSet(string fsm, string name, string? now) => Kind(fsm, name) is { } kind
        ? kind.Sets.Where(s => s.State == now && StateOf(s.Event) != null).Select(s => s.Event).FirstOrDefault()
        : null;

    /// <summary>(0.3.21 Task 10 Step 2) A set state that keeps a game static for some room changes, told to every
    /// player (not only the room's) so one who comes in later sees what the doer's game shows: the Lech's Wounded State
    /// sets LECH_WOUNDED for 3 (its SetStaticVariable), which its Wounded? reads first on each entry.</summary>
    private static readonly (string Name, string Event, string Static, int Rooms)[] Lasting =
        [("Caravan Lech", "@Wounded State", "LECH_WOUNDED", 3)];

    /// <summary>TrapFollow's room word's prefix ("Trap:" path "|" event).</summary>
    public const string TrapPrefix = "Trap:";

    /// <summary>The static and its room changes a room word's (path "|" event) set state keeps, or null.</summary>
    public static (string Static, int Rooms)? LastingOf(string word) {
        var bar = word.LastIndexOf('|');
        if (bar < 0) return null;
        var path = word.Substring(0, bar);
        var (name, ev) = (path.Substring(path.LastIndexOf('/') + 1), word.Substring(bar + 1));
        return Lasting.Where(l => name.StartsWith(l.Name, StringComparison.Ordinal) && l.Event == ev)
            .Select(l => ((string, int)?) (l.Static, l.Rooms)).FirstOrDefault();
    }

    /// <summary>Whether the server sends a word to every other player, not only the room's: a room word whose set
    /// state keeps a static (one word: a second sent in the same frame replaced the first, single data).</summary>
    public static bool ToEveryone(string state) => state.StartsWith(TrapPrefix, StringComparison.Ordinal) &&
                                                   LastingOf(state.Substring(TrapPrefix.Length)) != null;

    /// <summary>(0.3.21) The state a room word names ("@" and the state), set directly; null for an event.</summary>
    public static string? StateOf(string ev) => ev.StartsWith("@", StringComparison.Ordinal) ? ev.Substring(1) : null;

    /// <summary>(0.3.21) A player's hazard respawn sends that game's broken ones back whole at once: each kind's FSM,
    /// how its name starts, its event, the states seen just after a reset (its reset state passes inside one frame),
    /// the states only a reset leaves for those, and every state a reset leaves from.</summary>
    public static readonly (string Fsm, string Name, string Event, string[] Into, string[] Leaves, string[] From)[]
        Resets = [
            ("bone_crumble_plat", "bone_plat_", "HAZARD RESPAWNED", ["Hazard Respawn Reset", "Idle"],
                ["Crumble Antic", "Break", "Core Antic"], ["Crumble Antic", "Break", "Core Antic", "Rebuild"]),
            ("bone_crumble_plat", "crumble_plat_", "HAZARD RESPAWNED", ["Hazard Respawn Reset", "Idle"],
                ["Crumble Antic", "Break", "Core Antic"], ["Crumble Antic", "Break", "Core Antic", "Rebuild"]),
            ("Control", "crumble_plat_", "HAZARD RESPAWNED", ["Hazard Respawn Reset", "Idle"],
                ["Crumble Antic", "Break", "Core Antic"], ["Crumble Antic", "Break", "Core Antic", "Rebuild"]),
            // the same FSM under another name: bone_plat_02_crumble (probe_traps falling, 2026-11-10) and _crumble_tall
            ("Control", "bone_plat_", "HAZARD RESPAWNED", ["Hazard Respawn Reset", "Idle"],
                ["Crumble Antic", "Break", "Core Antic"], ["Crumble Antic", "Break", "Core Antic", "Rebuild"]),
            // (0.7) Return Antic leaves for Idle by itself too (Passing), so only its step tells of that
            ("Control", "lava_crumble_plat", "HAZARD RESPAWNED", ["Hazard Reset", "Idle"],
                ["Drop Antic", "Drop"], ["Drop Antic", "Drop", "Return Antic"]),
            // the mossy ones' FSM takes it too, but none in their 13 rooms has the EventRegister that brings it: a
            // respawned hero's own platform came back by its own wait (Wisp_07, 2026-12-16)
            ("Control", "moss_crumble_plat", "HAZARD RESPAWNED", ["Hazard Reset", "Idle"],
                ["Drop Antic", "Drop"], ["Drop Antic", "Drop", "Return Antic"]),
        ];

    /// <summary>(0.3.21) A crumbling platform's timed states and the state each one's own wait leads to. The game whose
    /// hero set it off tells each step ("@" and the next state); another game's platform waits for it, because a hit's
    /// or a respawn's pause stops the setting-off game's clock (0.17 s each), so its timers ran behind and the other game
    /// played a Core Antic or Rebuild the setting-off game never did (probe_traps fall, 2026-11-10_174448).</summary>
    public static readonly (string Fsm, string Name, (string From, string To)[] Steps)[] Steps = [
        ("bone_crumble_plat", "bone_plat_", [("Break", "Core Antic"), ("Core Antic", "Rebuild")]),
        ("bone_crumble_plat", "crumble_plat_", [("Break", "Core Antic"), ("Core Antic", "Rebuild")]),
        ("Control", "crumble_plat_", [("Break", "Core Antic"), ("Core Antic", "Rebuild")]),
        ("Control", "bone_plat_", [("Break", "Core Antic"), ("Core Antic", "Rebuild")]),
        ("Control", "lava_crumble_plat", [("Drop", "Return Antic"), ("Return Antic", "Return")]),
        ("Control", "moss_crumble_plat", [("Drop", "Return Antic"), ("Return Antic", "Return")]),
    ];

    /// <summary>(0.7) Step states that pass inside one frame, and the state a frame watch sees in their place: a lava
    /// or mossy platform's Return goes on to Idle at once.</summary>
    private static readonly (string Fsm, string Name, string Passes, string Seen)[] Passing =
        [("Control", "lava_crumble_plat", "Return", "Idle"), ("Control", "moss_crumble_plat", "Return", "Idle")];

    /// <summary>(0.3.21) How long past its own wait another game's platform waits for the step before taking it itself
    /// (the setting-off game left, or its word was lost).</summary>
    public const float StepWaitS = 1.0f;

    /// <summary>(0.3.21) The step word the setting-off game sends as its platform goes from one timed state to the next,
    /// or null.</summary>
    public static string? StepOf(string fsm, string name, string? before, string? now) =>
        StepsOf(fsm, name).Where(s => s.From == before && (s.To == now || Passing.Any(p => p.Fsm == fsm &&
                name.StartsWith(p.Name, StringComparison.Ordinal) && p.Passes == s.To && p.Seen == now)))
            .Select(s => "@" + s.To).FirstOrDefault();

    /// <summary>(0.3.21) The state a step word leads out of, or null for any other word.</summary>
    public static string? StepFrom(string fsm, string name, string ev) =>
        StepsOf(fsm, name).Where(s => "@" + s.To == ev).Select(s => s.From).FirstOrDefault();

    /// <summary>(0.3.21) The state a timed state's own wait leads to, or null if it is not a held one.</summary>
    public static string? NextOf(string fsm, string name, string? state) =>
        StepsOf(fsm, name).Where(s => s.From == state).Select(s => s.To).FirstOrDefault();

    /// <summary>(0.3.21) Whether another game's platform still waits for the step: in it <paramref name="since"/>
    /// seconds, its own wait <paramref name="wait"/>.</summary>
    public static bool HoldsStep(float since, float wait) => since < wait + StepWaitS;

    /// <summary>(0.3.21) Whether this game tells a platform's steps: its own hero set it off, and if another game's
    /// did too (both heroes on it at once, each game's set-off before the other's word), only the room's scene host's
    /// does, so exactly one game tells them and the other follows.</summary>
    public static bool TellsSteps(bool ownSetOff, bool otherSetOff, bool sceneHost) =>
        ownSetOff && (!otherSetOff || sceneHost);

    /// <summary>(0.7) Whether another game's word also hands it this kind's timed steps.</summary>
    public static bool Timed(string fsm, string name) => StepsOf(fsm, name).Length > 0;

    private static (string From, string To)[] StepsOf(string fsm, string name) => Own(name) ? [] : Steps
        .Where(k => k.Fsm == fsm && name.StartsWith(k.Name, StringComparison.Ordinal)).Select(k => k.Steps)
        .FirstOrDefault() ?? [];

    /// <summary>The Skull King's: they drop on his attack, which his fight's own follow sends (StageFollowed).</summary>
    private const string BossBoulders = "Bone_Boulder SK";

    /// <summary>(0.7.3) The Blue Whale's, from the pool: her fight's follow sends them (ThrownComponent). The ones that
    /// fall on the way out ("Bone_Boulder BlueWhale Escape") stand in the room and stay the room's.</summary>
    private const string WhaleBoulders = "Bone_Boulder BlueWhale(";

    /// <summary>(0.7) The Lava Challenge's platform under its own game's respawned hero (LAVA DEATH): another FSM with
    /// some of the lava platforms' state names.</summary>
    private const string RespawnPlat = "lava_crumble_plat respawn";

    /// <summary>Whether an object named as a kind is no trap of the room's.</summary>
    private static bool Own(string name) => name.StartsWith(BossBoulders, StringComparison.Ordinal) ||
                                            name.StartsWith(WhaleBoulders, StringComparison.Ordinal) ||
                                            name.StartsWith(RespawnPlat, StringComparison.Ordinal);

    private static (string Fsm, string Name, string[] Waits, (string State, string Event)[] Sets)? Kind(string fsm,
        string name) => Own(name) ? null : Kinds
        .Where(k => k.Fsm == fsm && name.StartsWith(k.Name, StringComparison.Ordinal))
        .Cast<(string, string, string[], (string, string)[])?>().FirstOrDefault();

    /// <summary>The event this game's own setting off of such an object sends the room (it just entered a set-off state
    /// from another), or null.</summary>
    public static string? Sets(string fsm, string name, string? before, string? now) {
        if (Kind(fsm, name) is not { } kind || before == now) return null;
        if (Reset(fsm, name) is { } reset && before != null && now != null && reset.Leaves.Contains(before) &&
            reset.Into.Contains(now)) return reset.Event;
        if (kind.Sets.Any(s => s.State == before)) return null;
        return kind.Sets.Where(s => s.State == now).Select(s => s.Event).FirstOrDefault();
    }

    /// <summary>Whether another game's word sets off this game's object: only one still waiting.</summary>
    public static bool Echoes(string fsm, string name, string? now, string ev) =>
        now != null && (Resets.Any(r => r.Event == ev)
            ? Reset(fsm, name) is { } reset && reset.Event == ev && reset.From.Contains(now)
            : Kind(fsm, name) is { } kind && kind.Waits.Contains(now));

    /// <summary>(0.4 world Task 7) Whether a TempPressurePlate's PreActivate (its drop's end) tells the room: it is not
    /// down yet in this game (its Activate is gateOpenDelay away), and this game's own hero dropped it, not another
    /// game's word (echoed).</summary>
    public static bool PlateTells(bool down, bool echoed) => !down && !echoed;

    private static (string Fsm, string Name, string Event, string[] Into, string[] Leaves, string[] From)? Reset(
        string fsm, string name) => Own(name) ? null : Resets.Where(r => r.Fsm == fsm && name.StartsWith(r.Name, StringComparison.Ordinal))
        .Cast<(string, string, string, string[], string[], string[])?>().FirstOrDefault();
}
