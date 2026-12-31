using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.3.20 Part C cause no. 2: The Marrow's crumbling platforms, chain-drop, Collapser Small, explode walls,
// tool_metal_deposit and falling boulders broke, rumbled or fell only in the game of the player who set them off
// (probe_traps, the object sweeps, the room walk): on the other screen a player fell through or walked past what was
// still whole, and a falling boulder hurt in one game only.
public class LocalTrapsTests {
    [Fact]
    public void A_crumbling_platform_stood_on_tells_the_room_its_crumble() {
        Assert.Equal("CRUMBLE", LocalTraps.Sets("bone_crumble_plat", "bone_plat_01_crumble (3)", "Idle", "Crumble Antic"));
        Assert.Equal("CRUMBLE", LocalTraps.Sets("bone_crumble_plat", "bone_plat_01_crumble_small", "Check Collision", "Crumble Antic"));
        Assert.Null(LocalTraps.Sets("bone_crumble_plat", "bone_plat_01_crumble (3)", "Crumble Antic", "Break"));
    }

    [Fact]
    public void Each_kind_is_set_off_by_its_own_event() {
        Assert.Equal("LAND", LocalTraps.Sets("Control", "Chain Drop Platform", "Idle", "Break Antic"));
        Assert.Equal("BREAK", LocalTraps.Sets("Control", "Chain Drop Platform", "Idle", "Slash Break"));
        Assert.Equal("BREAK", LocalTraps.Sets("Control", "Collapser Small (1)", "Idle", "Antic Type"));
        Assert.Equal("DROP", LocalTraps.Sets("Control", "Bone_Boulder (2)", "Shake", "Drop Antic"));
        Assert.Equal("STRIKE", LocalTraps.Sets("Control", "explode_wall (2)", "Idle", "Strike"));
        Assert.Equal("HIT", LocalTraps.Sets("Control", "tool_metal_deposit", "Idle", "Hit Register Event"));
    }

    // 0.3.21 Part C cause 3: Bone_03's bone_plat_02_crumble platforms (the magnet_platform_v2 sounds) run the crumbling
    // platform's FSM under the name Control, which no kind listed: one broke in the walker's game only (the Marrow walk,
    // Bone_03 left2: probe_touch_sources)
    [Fact]
    public void A_second_kind_of_crumbling_platform_tells_the_room_its_crumble() {
        Assert.Equal("CRUMBLE", LocalTraps.Sets("Control", "bone_plat_02_crumble (6)", "Check Collision", "Crumble Antic"));
        Assert.True(LocalTraps.Echoes("Control", "bone_plat_02_crumble (6)", "Idle", "CRUMBLE"));
        Assert.False(LocalTraps.Echoes("Control", "bone_plat_02_crumble (6)", "Break", "CRUMBLE"));
    }

    // 0.6 World B (NOTES 1056): Mount Fay's crumble_plat_peak_small and _tall run bone_crumble_plat under names that
    // don't start bone_plat_: stood on in the host's game (gone 0.5 to 3.8 s, as the game alone), never in the friend's
    [Fact]
    public void Mount_Fays_crumbling_platforms_tell_the_room_their_crumble_and_reset() {
        Assert.Equal("CRUMBLE", LocalTraps.Sets("bone_crumble_plat", "crumble_plat_peak_small (2)", "Idle", "Crumble Antic"));
        Assert.True(LocalTraps.Echoes("bone_crumble_plat", "crumble_plat_peak_tall (1)", "Idle", "CRUMBLE"));
        Assert.Equal("HAZARD RESPAWNED",
            LocalTraps.Sets("bone_crumble_plat", "crumble_plat_peak_small (3)", "Break", "Idle"));
        // the tall ones (Peak_01, Peak_05c, Peak_07: 7 in the dumps) run it under the name Control
        Assert.Equal("CRUMBLE", LocalTraps.Sets("Control", "crumble_plat_peak_tall (1)", "Check Collision", "Crumble Antic"));
        Assert.True(LocalTraps.Echoes("Control", "crumble_plat_peak_tall", "Idle", "CRUMBLE"));
        Assert.Equal("HAZARD RESPAWNED", LocalTraps.Sets("Control", "crumble_plat_peak_tall", "Core Antic", "Idle"));
    }

    // 0.7 (Dock_02's Bone Circler: its body lay on the platform in the host's game and fell into the lava in the
    // friend's): the Docks' lava_crumble_plat, 34 in ten rooms' dumps, one FSM. A hero's landing (COLLIDE) drops it for
    // Return Time, in the lander's game only: every crumble in 3 runs' logs was that game's own hero landing
    [Fact]
    public void A_lava_platform_landed_on_tells_the_room_its_drop() {
        Assert.Equal("COLLIDE", LocalTraps.Sets("Control", "lava_crumble_plat (2)", "Idle", "Drop Antic"));
        Assert.Null(LocalTraps.Sets("Control", "lava_crumble_plat (2)", "Drop Antic", "Drop"));
        Assert.Null(LocalTraps.Sets("Control", "lava_crumble_plat (2)", "Init", "Idle"));
        Assert.True(LocalTraps.Echoes("Control", "lava_crumble_plat", "Idle", "COLLIDE"));
        Assert.False(LocalTraps.Echoes("Control", "lava_crumble_plat", "Drop", "COLLIDE"));
    }

    [Fact]
    public void A_lava_platforms_respawn_reset_tells_the_room() {
        Assert.Equal("HAZARD RESPAWNED", LocalTraps.Sets("Control", "lava_crumble_plat (1)", "Drop", "Idle"));
        Assert.Equal("HAZARD RESPAWNED", LocalTraps.Sets("Control", "lava_crumble_plat (1)", "Drop Antic", "Hazard Reset"));
        Assert.Null(LocalTraps.Sets("Control", "lava_crumble_plat (1)", "Return Antic", "Idle")); // its own return
        Assert.True(LocalTraps.Echoes("Control", "lava_crumble_plat (1)", "Return Antic", "HAZARD RESPAWNED"));
        Assert.False(LocalTraps.Echoes("Control", "lava_crumble_plat (1)", "Idle", "HAZARD RESPAWNED"));
    }

    [Fact]
    public void A_lava_platforms_timed_steps_are_told() {
        Assert.Equal("@Return Antic", LocalTraps.StepOf("Control", "lava_crumble_plat", "Drop", "Return Antic"));
        // Return passes inside one frame: a watch sees Return Antic, then Idle
        Assert.Equal("@Return", LocalTraps.StepOf("Control", "lava_crumble_plat", "Return Antic", "Idle"));
        Assert.Equal("@Return", LocalTraps.StepOf("Control", "lava_crumble_plat", "Return Antic", "Return"));
        Assert.Null(LocalTraps.StepOf("Control", "lava_crumble_plat", "Return", "Idle"));
        Assert.Null(LocalTraps.StepOf("Control", "lava_crumble_plat", "Drop", "Idle")); // a reset
        Assert.Equal("Return Antic", LocalTraps.StepFrom("Control", "lava_crumble_plat", "@Return"));
        Assert.Equal("Return", LocalTraps.NextOf("Control", "lava_crumble_plat", "Return Antic"));
        Assert.True(LocalTraps.Timed("Control", "lava_crumble_plat (3)"));
        Assert.True(LocalTraps.Timed("bone_crumble_plat", "bone_plat_01_crumble"));
        Assert.False(LocalTraps.Timed("Control", "Bone_Boulder"));
    }

    // 0.7 (the project, 2026-12-16): the mossy platforms, 51 in 13 rooms' dumps (Aqueduct_04, Bay_06, ten Shadow
    // rooms, Wisp_07), the lava platform's FSM to the last wait under another name: each went in the lander's game only
    [Fact]
    public void A_mossy_platform_landed_on_tells_the_room_its_drop() {
        Assert.Equal("COLLIDE", LocalTraps.Sets("Control", "moss_crumble_plat (5)", "Idle", "Drop Antic"));
        Assert.Null(LocalTraps.Sets("Control", "moss_crumble_plat", "Drop Antic", "Drop"));
        Assert.True(LocalTraps.Echoes("Control", "moss_crumble_plat", "Idle", "COLLIDE"));
        Assert.False(LocalTraps.Echoes("Control", "moss_crumble_plat", "Drop", "COLLIDE"));
    }

    [Fact]
    public void A_mossy_platforms_respawn_reset_tells_the_room() {
        Assert.Equal("HAZARD RESPAWNED", LocalTraps.Sets("Control", "moss_crumble_plat (5)", "Drop", "Idle"));
        Assert.Null(LocalTraps.Sets("Control", "moss_crumble_plat (5)", "Return Antic", "Idle")); // its own return
        Assert.True(LocalTraps.Echoes("Control", "moss_crumble_plat (5)", "Return Antic", "HAZARD RESPAWNED"));
        Assert.False(LocalTraps.Echoes("Control", "moss_crumble_plat (5)", "Idle", "HAZARD RESPAWNED"));
    }

    [Fact]
    public void A_mossy_platforms_timed_steps_are_told() {
        Assert.Equal("@Return Antic", LocalTraps.StepOf("Control", "moss_crumble_plat", "Drop", "Return Antic"));
        Assert.Equal("@Return", LocalTraps.StepOf("Control", "moss_crumble_plat", "Return Antic", "Idle"));
        Assert.Null(LocalTraps.StepOf("Control", "moss_crumble_plat", "Drop", "Idle")); // a reset
        Assert.Equal("Return", LocalTraps.NextOf("Control", "moss_crumble_plat", "Return Antic"));
        Assert.True(LocalTraps.Timed("Control", "moss_crumble_plat (9)"));
    }

    // 0.7 (the one-game search, NOTES 2611): bone_plat_crumble_tall (Bone_East_LavaChallenge 3, Abyss_09 7) runs the
    // crumbling platforms' FSM under the name Control, as bone_plat_02_crumble does: each went in the lander's game only
    [Fact]
    public void A_tall_bone_platform_landed_on_tells_the_room() {
        Assert.Equal("CRUMBLE", LocalTraps.Sets("Control", "bone_plat_crumble_tall (3)", "Check Collision", "Crumble Antic"));
        Assert.True(LocalTraps.Echoes("Control", "bone_plat_crumble_tall", "Idle", "CRUMBLE"));
        Assert.False(LocalTraps.Echoes("Control", "bone_plat_crumble_tall", "Break", "CRUMBLE"));
        Assert.Equal("CRUMBLE", LocalTraps.Sets("Control", "bone_plat_02_crumble (6)", "Idle", "Crumble Antic"));
    }

    [Fact]
    public void A_tall_bone_platforms_respawn_reset_tells_the_room() {
        Assert.Equal("HAZARD RESPAWNED", LocalTraps.Sets("Control", "bone_plat_crumble_tall (4)", "Core Antic", "Idle"));
        Assert.Null(LocalTraps.Sets("Control", "bone_plat_crumble_tall (4)", "Rebuild", "Idle")); // its own return
        Assert.True(LocalTraps.Echoes("Control", "bone_plat_crumble_tall (4)", "Rebuild", "HAZARD RESPAWNED"));
    }

    [Fact]
    public void A_tall_bone_platforms_timed_steps_are_told() {
        Assert.Equal("@Core Antic", LocalTraps.StepOf("Control", "bone_plat_crumble_tall (5)", "Break", "Core Antic"));
        Assert.Equal("@Rebuild", LocalTraps.StepOf("Control", "bone_plat_crumble_tall (5)", "Core Antic", "Rebuild"));
        Assert.True(LocalTraps.Timed("Control", "bone_plat_crumble_tall (5)"));
    }

    // each mossy platform's child "Hero Shover" has a Control FSM too: it moves its own game's hero out of the way
    [Fact]
    public void A_mossy_platforms_hero_shover_stays_each_games_own() {
        Assert.Null(LocalTraps.Sets("Control", "Hero Shover", "Idle", "Shove"));
        Assert.False(LocalTraps.Timed("Control", "Hero Shover"));
    }

    // the Lava Challenge's "lava_crumble_plat respawn" comes up under its own game's respawned hero (LAVA DEATH), with
    // other states behind the same names: each game's own
    [Fact]
    public void The_lava_challenges_respawn_platform_stays_each_games_own() {
        Assert.Null(LocalTraps.Sets("Control", "lava_crumble_plat respawn", "Idle", "Drop Antic"));
        Assert.Null(LocalTraps.Sets("Control", "lava_crumble_plat respawn", "Drop Antic", "Idle"));
        Assert.False(LocalTraps.Echoes("Control", "lava_crumble_plat respawn", "Idle", "COLLIDE"));
        Assert.False(LocalTraps.Echoes("Control", "lava_crumble_plat respawn", "Drop", "HAZARD RESPAWNED"));
        Assert.False(LocalTraps.Timed("Control", "lava_crumble_plat respawn"));
    }

    // 0.6 World B, 6a B (probe_6ab_red_plat): a hero landing on a memory plat breaks it (its Tilt Plat's landing sends
    // its parent's Control TILT PLAT LANDED; Break moves the plat away for 2.25 s) in the lander's game only: the
    // other game's stayed Idle, a floor there where the lander's had none
    [Fact]
    public void A_memory_plat_tells_the_room_its_break() {
        Assert.Equal("TILT PLAT LANDED", LocalTraps.Sets("Control", "memory_ground_plat (6)", "Idle", "Break Antic"));
        Assert.Equal("TILT PLAT LANDED", LocalTraps.Sets("Control", "memory_ground_plat", "Idle", "Break Antic"));
        Assert.True(LocalTraps.Echoes("Control", "memory_ground_plat (3)", "Idle", "TILT PLAT LANDED"));
        Assert.False(LocalTraps.Echoes("Control", "memory_ground_plat (3)", "Break", "TILT PLAT LANDED"));
        Assert.Null(LocalTraps.Sets("Control", "memory_ground_plat (6)", "Break", "Reform"));
    }

    // 0.4 Stage 2's check: Bone_East_20's Wind Rock (8) struck in one game only (the doer's copy's swing there, the
    // doer's own swing missing in its own) stayed whole in the doer's game, Idle with the arrived saved value. Its
    // Control is the explode wall's sequence under other names: STRIKE passes Set PD into Strike inside one frame
    [Fact]
    public void A_wind_rock_struck_tells_the_room_its_strike() {
        Assert.Equal("STRIKE", LocalTraps.Sets("Control", "Wind Rock (8)", "Idle", "Strike"));
        Assert.Equal("STRIKE", LocalTraps.Sets("Control", "Wind Rock (8)", "Idle", "Set PD"));
        Assert.Null(LocalTraps.Sets("Control", "Wind Rock (8)", "Set PD", "Strike"));
        Assert.Equal("STRIKE S", LocalTraps.Sets("Control", "Wind Rock (10)", "Idle", "Rumble S"));
        Assert.True(LocalTraps.Echoes("Control", "Wind Rock (8)", "Idle", "STRIKE"));
        Assert.False(LocalTraps.Echoes("Control", "Wind Rock (8)", "Rumble", "STRIKE"));
    }

    [Fact]
    public void Other_objects_and_moves_tell_nobody() {
        Assert.Null(LocalTraps.Sets("Control", "Bone Beast", "Idle", "Strike"));
        // the Skull King's boulders drop on his own attack, which his fight's follow already sends (StageFollowed)
        Assert.Null(LocalTraps.Sets("Control", "Bone_Boulder SK (19)", "Shake", "Drop Antic"));
        Assert.False(LocalTraps.Echoes("Control", "Bone_Boulder SK (19)", "Idle", "DROP"));
        // (0.7.3) nor the Blue Whale's, which her fight's follow sends; the ones that fall on the way out stay the room's
        Assert.Null(LocalTraps.Sets("Control", "Bone_Boulder BlueWhale(Clone)", "Shake", "Drop Antic"));
        Assert.Equal("DROP", LocalTraps.Sets("Control", "Bone_Boulder BlueWhale Escape (4)", "Shake", "Drop Antic"));
        Assert.Null(LocalTraps.Sets("Control", "Bone_Boulder", "Drop Antic", "Drop"));
        Assert.Null(LocalTraps.Sets("Control", "Chain Drop Platform", "Init", "Idle"));
    }

    // 0.3.21: a player's hazard respawn sends the room's broken crumbling platforms back whole at once (HAZARD
    // RESPAWNED) in that player's game only: on the other screen they stayed broken about 1.7 s more (probe_traps,
    // probe_crumble_reset); and Bone_01's Collapser Small (1) goes Idle, Antic, Break, never the Antic Type listed
    [Fact]
    public void A_respawns_platform_reset_tells_the_room() {
        // its reset state passes inside one frame: a broken one seen going straight to Idle was reset
        Assert.Equal("HAZARD RESPAWNED", LocalTraps.Sets("bone_crumble_plat", "bone_plat_01_crumble (2)", "Break", "Idle"));
        Assert.Equal("HAZARD RESPAWNED",
            LocalTraps.Sets("bone_crumble_plat", "bone_plat_01_crumble (2)", "Core Antic", "Hazard Respawn Reset"));
        Assert.Null(LocalTraps.Sets("bone_crumble_plat", "bone_plat_01_crumble (2)", "Hazard Respawn Reset", "Idle"));
        // a rebuild's own end (Rebuild, then Idle) is no reset
        Assert.Null(LocalTraps.Sets("bone_crumble_plat", "bone_plat_01_crumble (2)", "Rebuild", "Idle"));
        Assert.Equal("BREAK", LocalTraps.Sets("Control", "Collapser Small (1)", "Idle", "Antic"));
    }

    // 0.3.21: Bone_03's bone_plat_02_crumble runs the same FSM under the name Control; a player's respawn reset it
    // in that game only, and the other game played its Rebuild (probe_traps falling, 2026-11-10_174448)
    [Fact]
    public void The_control_kinds_respawn_reset_tells_the_room_too() {
        Assert.Equal("HAZARD RESPAWNED", LocalTraps.Sets("Control", "bone_plat_02_crumble (4)", "Core Antic", "Idle"));
        Assert.Null(LocalTraps.Sets("Control", "bone_plat_02_crumble (4)", "Rebuild", "Idle"));
        Assert.True(LocalTraps.Echoes("Control", "bone_plat_02_crumble (4)", "Rebuild", "HAZARD RESPAWNED"));
        Assert.False(LocalTraps.Echoes("Control", "bone_plat_02_crumble (4)", "Idle", "HAZARD RESPAWNED"));
    }

    // 0.3.21: a hit's or respawn's pause stops the faller's clock, so its platform ran behind the other game's (the
    // project's 18:15 ruling 2): the setting-off game tells each step and the other game's platform waits for it
    [Fact]
    public void The_setting_off_game_tells_each_timed_step() {
        Assert.Equal("@Core Antic", LocalTraps.StepOf("bone_crumble_plat", "bone_plat_01_crumble_small", "Break", "Core Antic"));
        Assert.Equal("@Rebuild", LocalTraps.StepOf("Control", "bone_plat_02_crumble (4)", "Core Antic", "Rebuild"));
        Assert.Null(LocalTraps.StepOf("bone_crumble_plat", "bone_plat_01_crumble", "Crumble Antic", "Break"));
        Assert.Null(LocalTraps.StepOf("Control", "Bone_Boulder", "Break", "Core Antic"));
    }

    [Fact]
    public void Another_games_platform_waits_for_the_step_only_in_a_timed_state() {
        Assert.Equal("Break", LocalTraps.StepFrom("bone_crumble_plat", "bone_plat_01_crumble (2)", "@Core Antic"));
        Assert.Equal("Core Antic", LocalTraps.StepFrom("Control", "bone_plat_02_crumble (4)", "@Rebuild"));
        Assert.Null(LocalTraps.StepFrom("bone_crumble_plat", "bone_plat_01_crumble", "CRUMBLE"));
        Assert.Null(LocalTraps.StepFrom("Dialogue", "Caravan Lech", "@Wounded State"));
        Assert.Equal("Rebuild", LocalTraps.NextOf("bone_crumble_plat", "bone_plat_01_crumble", "Core Antic"));
        Assert.Null(LocalTraps.NextOf("bone_crumble_plat", "bone_plat_01_crumble", "Rebuild"));
        Assert.Null(LocalTraps.NextOf("bone_crumble_plat", "bone_plat_01_crumble", "Idle"));
    }

    [Fact]
    public void A_platform_both_heroes_set_off_has_one_step_teller() {
        Assert.True(LocalTraps.TellsSteps(true, true, true));   // the scene host's game
        Assert.False(LocalTraps.TellsSteps(true, true, false)); // the other game follows it
        Assert.True(LocalTraps.TellsSteps(true, false, false)); // one hero: that hero's game, host or not
        Assert.False(LocalTraps.TellsSteps(false, true, true)); // another game's set-off: follows
    }

    [Fact]
    public void The_wait_for_a_step_ends_a_second_past_its_own() {
        Assert.True(LocalTraps.HoldsStep(2.5f, 2f));
        Assert.True(LocalTraps.HoldsStep(2.99f, 2f));
        Assert.False(LocalTraps.HoldsStep(3.01f, 2f)); // the setting-off game left or its word was lost: it goes on
    }

    [Fact]
    public void Another_games_reset_resets_only_a_broken_platform() {
        Assert.True(LocalTraps.Echoes("bone_crumble_plat", "bone_plat_01_crumble", "Break", "HAZARD RESPAWNED"));
        Assert.True(LocalTraps.Echoes("bone_crumble_plat", "bone_plat_01_crumble", "Rebuild", "HAZARD RESPAWNED"));
        Assert.False(LocalTraps.Echoes("bone_crumble_plat", "bone_plat_01_crumble", "Idle", "HAZARD RESPAWNED"));
        Assert.False(LocalTraps.Echoes("Control", "Bone_Boulder", "Shake", "HAZARD RESPAWNED"));
    }

    [Fact]
    public void Another_games_word_sets_off_only_one_still_waiting() {
        Assert.True(LocalTraps.Echoes("bone_crumble_plat", "bone_plat_01_crumble", "Idle", "CRUMBLE"));
        Assert.True(LocalTraps.Echoes("Control", "Bone_Boulder", "Shake", "DROP"));
        Assert.False(LocalTraps.Echoes("bone_crumble_plat", "bone_plat_01_crumble", "Break", "CRUMBLE"));
        Assert.False(LocalTraps.Echoes("Control", "Bone Beast", "Idle", "STRIKE"));
    }

    // (0.3.21) Bone_12's jails broke in the hitter's game only: the other player's stayed locked, its Pilgrim
    // StaffWielder and Thief NPC Save never let out (probe_reveals, c-reveals-p2-2.log). Only the break is told: a hit's
    // Hit Pos Check cancels by the local hero's side, so hit counts could differ between games.
    [Fact]
    public void A_jail_door_tells_the_room_its_break_only() {
        Assert.Equal("BREAK", LocalTraps.Sets("Control", "jail_door (1)", "Idle", "Break"));
        Assert.Equal("BREAK", LocalTraps.Sets("Control", "jail_door (2)", "Hit", "Break"));
        Assert.Null(LocalTraps.Sets("Control", "jail_door (1)", "Idle", "Hit"));
        Assert.Null(LocalTraps.Sets("Control", "jail_door (1)", "Hit", "Idle"));
    }

    [Fact]
    public void Another_games_jail_break_breaks_a_door_still_shut() {
        Assert.True(LocalTraps.Echoes("Control", "jail_door (1)", "Idle", "BREAK"));
        Assert.True(LocalTraps.Echoes("Control", "jail_door (2)", "Hit", "BREAK"));
        Assert.False(LocalTraps.Echoes("Control", "jail_door (1)", "Break", "BREAK"));
    }

    // (0.3.21) Bone_10's Caravan Lech came out wounded in the game of the player back by the Spa Door only: each game's
    // Dialogue reads its own hero's entry door, the other player's Lech stood well (probe_lech, c-flyer-p2-3.log). No
    // event leads from Idle to its Wounded State, so the room is told the state itself, which a game sets directly.
    [Fact]
    public void The_caravan_lech_tells_the_room_its_wounded_state() {
        Assert.Equal("@Wounded State", LocalTraps.Sets("Dialogue", "Caravan Lech", "Wounded?", "Wounded State"));
        Assert.Null(LocalTraps.Sets("Dialogue", "Caravan Lech", "Init", "Idle"));
        Assert.True(LocalTraps.Echoes("Dialogue", "Caravan Lech", "Idle", "@Wounded State"));
        Assert.False(LocalTraps.Echoes("Dialogue", "Caravan Lech", "Wounded State", "@Wounded State"));
    }

    // marrow_reveals (c-mreveals-g13-p3-1.log): the doer's Lech was already in its Wounded State when TrapFollow first
    // looked at the room (its hero in position at once by the Spa Door), so no change was ever seen and nothing told
    [Fact]
    public void A_state_told_kind_first_seen_in_its_state_tells_the_room() {
        Assert.Equal("@Wounded State", LocalTraps.SeenSet("Dialogue", "Caravan Lech", "Wounded State"));
        Assert.Null(LocalTraps.SeenSet("Dialogue", "Caravan Lech", "Idle"));
        // a terrain object seen first broken is its saved state, not a setting off
        Assert.Null(LocalTraps.SeenSet("Control", "jail_door (1)", "Break"));
        Assert.Null(LocalTraps.SeenSet("Control", "explode_wall (3)", "Strike"));
    }

    [Fact]
    public void A_word_naming_a_state_is_set_directly() {
        Assert.Equal("Wounded State", LocalTraps.StateOf("@Wounded State"));
        Assert.Null(LocalTraps.StateOf("BREAK"));
    }

    // 0.3.21 Task 10 Step 2: the Lech's Wounded State keeps LECH_WOUNDED for 3 room changes (its SetStaticVariable),
    // which its Wounded? reads first on the next entry; the room word reached only the players in the room, so a player
    // who came in later saw the Lech well (known differences, cause 15). One word: a second ArenaFollow sent in the
    // same frame replaced the first (single data), and every game away from the room dropped a word for it
    [Fact]
    public void A_wound_that_lasts_rooms_keeps_its_static_in_every_game() {
        const string word = "Black Thread States Thread Only Variant/Normal World/Caravan/Caravan State Regular/Caravan Lech|@Wounded State";
        Assert.Equal(("LECH_WOUNDED", 3), LocalTraps.LastingOf(word));
        Assert.Null(LocalTraps.LastingOf("Caravan/Caravan Lech|BREAK"));
        Assert.Null(LocalTraps.LastingOf("Jail Scene 1/jail_door (1)|@Wounded State"));
        Assert.Null(LocalTraps.LastingOf("no bar"));
        Assert.True(LocalTraps.ToEveryone("Trap:" + word));
        Assert.False(LocalTraps.ToEveryone("Trap:Jail Scene 1/jail_door (1)|BREAK"));
        Assert.False(LocalTraps.ToEveryone("Bell:" + word));
    }

    // 0.4 world, 3a A's lag pass: Bone_01b's Pilgrim trip wires (and Mosstown_02's, Chapel_Wanderer's) snapped in the
    // walker's game only: there its spikes rose and killed, the other game's wire stayed Idle and its spikes Dormant
    // (3a-lag-host-p3, 3a-lag-hostff-p3). A wire's Idle takes a hero's trigger box, enemies' and its Enemy Detector's,
    // never the other player's copy (Default layer); its Cam Checks cancel a wire out of that game's camera, so another
    // game's wire is set to Snap directly, which sends its trap folder TRAP. Snap's way on (Cog Audio) is no new word.
    [Fact]
    public void A_pilgrim_trap_wire_snapped_tells_the_room_its_snap() {
        Assert.Equal("@Snap", LocalTraps.Sets("Control", "Pilgrim Trap Wire", "Touch", "Snap"));
        Assert.Equal("@Snap", LocalTraps.Sets("Control", "Pilgrim Trap Wire (1)", "Cam Check 2", "Snap"));
        Assert.Null(LocalTraps.Sets("Control", "Pilgrim Trap Wire (1)", "Snap", "Cog Audio"));
        Assert.Null(LocalTraps.Sets("Control", "Pilgrim Trap Wire", "Idle", "Cam Check"));
        Assert.Equal("@Snap", LocalTraps.Sets("Control", "Swamp Trap Wire (3)", "Touch", "Snap"));
        Assert.True(LocalTraps.Echoes("Control", "Swamp Trap Wire (3)", "Idle", "@Snap"));
        // the spikes are each game's own wire's: its Snap sends them TRAP
        Assert.Null(LocalTraps.Sets("Control", "Pilgrim Trap Spike (2)", "Dormant", "End"));
        Assert.True(LocalTraps.Echoes("Control", "Pilgrim Trap Wire (5)", "Idle", "@Snap"));
        Assert.False(LocalTraps.Echoes("Control", "Pilgrim Trap Wire (5)", "Cog Audio", "@Snap"));
    }

    // 0.4 world Task 8: Hunter's March trap plates (Ant_04, Ant_04_left, Ant_20, Bone_East_17b, Bone_East_18,
    // Bone_East_18b) fired in the stepping player's game only: there its sickle swung or its cage came down, and the
    // other game's plate stayed Idle (Task 3's sweep, NOTES 518). A plate's Idle takes a hero's trigger only; its
    // Cam Check cancels a plate out of that game's camera, so another game's plate is set to Step directly.
    [Fact]
    public void A_trap_plate_stepped_on_tells_the_room_its_step() {
        Assert.Equal("@Step", LocalTraps.Sets("Control", "Hunter Trap Plate (1)", "Idle", "Step"));
        Assert.Equal("@Step", LocalTraps.Sets("Control", "Hunter Trap Plate", "Cam Check", "Step"));
        Assert.Null(LocalTraps.Sets("Control", "Hunter Trap Plate (10)", "Step", "Activate Device"));
        Assert.Null(LocalTraps.Sets("Control", "Hunter Trap Plate (10)", "Reset Timer", "Wait For Hero Clear"));
        // a one-shot plate saved down goes to Activated as its room loads: no step
        Assert.Null(LocalTraps.Sets("Control", "Hunter Trap Plate (2)", "Idle", "Activated"));
        // the sickle a plate swings is the plate's device: each game's own plate sends it ACTIVATE
        Assert.Null(LocalTraps.Sets("Control", "Hunter Sickle Trap (3)", "Idle", "Pre Delay"));
    }

    // 0.4 world (Task 11's bells, the project's ruling): Belltown_04's Drop Bell drops on DROP, which its alert
    // range sends for a player in it (or on TINKED), then waits 8 s in Reset Pause; a copy the other game never saw in
    // its range left that game's bell up while the doer's was down, the two cycles out of step (NOTES 534's trace).
    // The arena's DropBell (no space) is its boss's.
    [Fact]
    public void A_drop_bell_dropped_in_one_game_drops_the_other_games_still_up() {
        Assert.Equal("DROP", LocalTraps.Sets("Control", "Drop Bell (2)", "Idle", "Drop Antic"));
        Assert.Null(LocalTraps.Sets("Control", "Drop Bell (2)", "Drop Antic", "Drop Start"));
        Assert.Null(LocalTraps.Sets("Control", "Drop Bell", "Emerge To Ready", "Idle"));
        Assert.True(LocalTraps.Echoes("Control", "Drop Bell (2)", "Idle", "DROP"));
        Assert.False(LocalTraps.Echoes("Control", "Drop Bell (2)", "Reset Pause", "DROP"));
        Assert.False(LocalTraps.Echoes("Control", "Drop Bell (2)", "Dropping", "DROP"));
        Assert.Null(LocalTraps.Sets("Control", "DropBell 1", "Idle", "Drop Antic"));
    }

    // 0.4 world (3b A, the project's ruling on the Lava Challenge's door): its floor, struck by one hero
    // (explode_floor_battle's STRIKE), explodes and registers BATTLE FLOOR EXPLODE, which wakes the Rising Lava; the
    // other game's floor was never struck, so its lava stayed Hidden, never rose, never sent its END's LAVA CHALLENGE
    // COMPLETE, and that game's entrance door stayed shut after the win (lavadoorend2-p3, both orders)
    [Fact]
    public void The_lava_challenges_floor_struck_in_one_game_explodes_in_the_others() {
        Assert.Equal("STRIKE", LocalTraps.Sets("Control", "explode_floor_battle", "Idle", "Strike"));
        Assert.True(LocalTraps.Echoes("Control", "explode_floor_battle", "Idle", "STRIKE"));
        Assert.False(LocalTraps.Echoes("Control", "explode_floor_battle", "Rumble", "STRIKE"));
        Assert.Null(LocalTraps.Sets("Control", "explode_floor_battle", "Strike", "Rumble"));
    }

    [Fact]
    public void Another_games_step_presses_only_a_plate_still_up() {
        Assert.True(LocalTraps.Echoes("Control", "Hunter Trap Plate (4)", "Idle", "@Step"));
        Assert.False(LocalTraps.Echoes("Control", "Hunter Trap Plate (4)", "Reset Timer", "@Step"));
        Assert.False(LocalTraps.Echoes("Control", "Hunter Trap Plate (4)", "Wait For Hero Clear", "@Step"));
        Assert.False(LocalTraps.Echoes("Control", "Hunter Trap Plate (2)", "Activated", "@Step"));
        Assert.Equal("Step", LocalTraps.StateOf("@Step"));
    }

    // A plate's cage comes down in each game whose plate stepped (its own hero caught if in range, else empty with its
    // Terrain), and 4 hits within 15 units break it: told, so a cage either player breaks lets the caught one out in
    // both games, and no game keeps a shut cage's solid.
    [Fact]
    public void A_trap_cage_broken_tells_the_room_its_break() {
        Assert.Equal("@Break", LocalTraps.Sets("Control", "Hunter Trap Cage (1)", "Hit", "Break"));
        Assert.Equal("@Break", LocalTraps.Sets("Control", "Hunter Trap Cage", "Idle", "Break"));
        Assert.Null(LocalTraps.Sets("Control", "Hunter Trap Cage", "Init", "Activated"));
        Assert.Null(LocalTraps.Sets("Control", "Hunter Trap Cage", "Range Check", "Miss"));
        Assert.True(LocalTraps.Echoes("Control", "Hunter Trap Cage (1)", "Idle", "@Break"));
        Assert.True(LocalTraps.Echoes("Control", "Hunter Trap Cage (1)", "Hit", "@Break"));
        // a cage not come down in this game (its plate not stepped here) stays as it is
        Assert.False(LocalTraps.Echoes("Control", "Hunter Trap Cage (1)", "Init", "@Break"));
        Assert.False(LocalTraps.Echoes("Control", "Hunter Trap Cage (1)", "Activated", "@Break"));
    }

    // 0.4 world Task 7 Step 2: Dock_03's ambush went off in the doer's game alone (probe_t7_gates, 2026-11-17 03:51):
    // there its roof exploded and its two enemies woke and attacked; the other game's stayed Idle, its roof solid and
    // its enemies off. Its Idle takes a hero's trigger only (ENTER -> Explode, then Bomber Entry wakes the enemies).
    [Fact]
    public void An_ambush_walked_into_tells_the_room() {
        Assert.Equal("ENTER", LocalTraps.Sets("Control", "Dock Bomber Ambush", "Idle", "Explode"));
        Assert.Null(LocalTraps.Sets("Control", "Dock Bomber Ambush", "Explode", "Bomber Entry"));
        Assert.Null(LocalTraps.Sets("Control", "Dock Bomber Ambush", "Wait", "Idle"));
        Assert.True(LocalTraps.Echoes("Control", "Dock Bomber Ambush", "Idle", "ENTER"));
        // one already gone off (or waiting out its start) stays as it is
        Assert.False(LocalTraps.Echoes("Control", "Dock Bomber Ambush", "Bomber Entry", "ENTER"));
        Assert.False(LocalTraps.Echoes("Control", "Dock Bomber Ambush", "Wait", "ENTER"));
    }

    // 0.4 world Task 7 Step 2: Dock_15's steam door opened in the presser's game alone (probe_t7_gates, 2026-11-17):
    // its TempPressurePlate (a component, no FSM) fires Activated, which opens its TempGate, in the game whose own
    // hero stood on it. A plate tells the room at the end of its drop (PreActivate, gateOpenDelay before Activate,
    // so each game's door opens together), when it is still up in this game and the room's word did not drop it.
    // 0.5 enemies B Task 5: Shakra's bell pole in Greymoor_08 (her final quest done) called her in the hitter's game
    // alone (NOTES 458, probe_shakra_pole): its Control's Idle takes a hit (ReceivedDamage HIT), and Hit's Send Event
    // sends MAPPER CALL to the register, which brings her in. During her spar the pole is Inert (MAPPER SPAR START).
    [Fact]
    public void Shakras_bell_pole_hit_here_tells_the_room() {
        Assert.Equal("HIT", LocalTraps.Sets("Control", "Mapper Call Pole", "Idle", "Hit"));
        Assert.Null(LocalTraps.Sets("Control", "Mapper Call Pole", "Hit", "Send Event"));
        Assert.Null(LocalTraps.Sets("Control", "Mapper Call Pole", "Send Event", "Idle"));
        Assert.True(LocalTraps.Echoes("Control", "Mapper Call Pole", "Idle", "HIT"));
        // a pole mid-hit, or Inert while she spars in this game, stays as it is
        Assert.False(LocalTraps.Echoes("Control", "Mapper Call Pole", "Hit", "HIT"));
        Assert.False(LocalTraps.Echoes("Control", "Mapper Call Pole", "Inert", "HIT"));
    }

    // 0.5 World A, 5a A: Song_10's chain platform breaker. A hit on its Vine (Vine Cut: NAIL HIT, Hit) sends its Rope
    // Plat CUT (Idle to Fall): the weight falls, and Break sends the Collapser Small below it BREAK, which opens the
    // floor. Cut in one game only, the other kept its vine, weight and floor (the world sweep's Song_10 rows, four
    // orders: the vine 67.8 to 75.0 apart, "solids: the doer's game alone changed ... Collapser Small/Bottom Block")
    [Fact]
    public void Song_10s_chain_platform_breaker_cut_here_tells_the_room() {
        Assert.Equal("CUT", LocalTraps.Sets("Rope Plat", "Chain Platform Breaker", "Idle", "Fall"));
        Assert.Null(LocalTraps.Sets("Rope Plat", "Chain Platform Breaker", "Fall", "Break"));
        Assert.True(LocalTraps.Echoes("Rope Plat", "Chain Platform Breaker", "Idle", "CUT"));
        // a weight already falling here, or the other rooms' Rope Plats (Bone_04's and Under_27's barrel platforms,
        // kept by their saved values), stays as it is
        Assert.False(LocalTraps.Echoes("Rope Plat", "Chain Platform Breaker", "Fall", "CUT"));
        Assert.Null(LocalTraps.Sets("Rope Plat", "Fall_platform_barrel", "Idle", "Fall"));
    }

    // 0.7 looks (a known problem taken by the rule of Dec 8; the row of 2026-11-29): the weight and the floor
    // follow, but the vine itself stayed hanging on the other screen. Its own FSM, Vine Cut, goes Idle, NAIL HIT, Check
    // (its game's hero above it, else CANCEL), Left or Right, Hit (the cut's shake, shred and the weight's CUT), then
    // Destroy, which destroys its Sprites (probe_song10_vine's dump, run 2026-12-09 on pair 3). A NAIL HIT in another
    // game reads that game's hero and slash, so Destroy is set there directly
    [Fact]
    public void Song_10s_cut_vine_tells_the_room_its_destroy() {
        Assert.Equal("@Destroy", LocalTraps.Sets("Vine Cut", "Vine", "Hit", "Destroy"));
        Assert.Null(LocalTraps.Sets("Vine Cut", "Vine", "Idle", "Check"));
        Assert.True(LocalTraps.Echoes("Vine Cut", "Vine", "Idle", "@Destroy"));
        // a vine already cut here stays as it is
        Assert.False(LocalTraps.Echoes("Vine Cut", "Vine", "Destroy", "@Destroy"));
    }

    // 0.5 World B, 5d: the Dust Maze's spike droppers (Dust_Maze_08's Mist Maze Controller/Trap Sets/Level Set (10)).
    // Idle's alert range sends FALL (Fall Antic, Fall, then Land, which it never leaves: a fallen dropper is terrain).
    // Under 50 ms lag a copy that never came into the other game's range left that game's dropper up: "solids: the
    // host's game alone changed ... Dust Trap Spike Dropper/Terrain Collider" (friend order; the friend's game alone in
    // the friend-first order)
    [Fact]
    public void A_Dust_Maze_spike_dropper_fallen_here_tells_the_room() {
        Assert.Equal("FALL", LocalTraps.Sets("Control", "Dust Trap Spike Dropper", "Idle", "Fall Antic"));
        Assert.Null(LocalTraps.Sets("Control", "Dust Trap Spike Dropper", "Fall Antic", "Fall"));
        Assert.True(LocalTraps.Echoes("Control", "Dust Trap Spike Dropper", "Idle", "FALL"));
        Assert.False(LocalTraps.Echoes("Control", "Dust Trap Spike Dropper", "Land", "FALL"));
    }

    [Fact]
    public void A_pressure_plate_pressed_here_tells_the_room() {
        Assert.True(LocalTraps.PlateTells(false, false));
        Assert.False(LocalTraps.PlateTells(false, true));
        Assert.False(LocalTraps.PlateTells(true, false));
    }
}
