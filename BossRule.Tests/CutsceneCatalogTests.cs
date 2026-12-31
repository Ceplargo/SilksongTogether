using System.IO;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class CutsceneCatalogTests {
    private static readonly string Shipped = File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "cutscenes.json"));

    [Fact]
    public void The_shipped_catalog_loads_every_cutscene_with_its_room_fsm_and_start() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(63, entries.Count);  // the broken Second Sentinel's (0.7.4); Sea of Sorrow's 4 and its 3 trips, the Pirate Captain's four (0.7.3); the Shaman's two shrines (0.7.2); 28 cutscenes, the Bell Beast's heart's memory part and the Widow's (Memory_Needolin) (0.4 world Task 17; no Fourth Chorus heart: the game has no Memory_Silk_Heart_SongGolem); Act 2's 7 (0.5 world B Task 4); Under_20's Architect crest and Under_18's Clawline shrine (0.5 world B, UNDERSTORE); Act 2's two Silk Hearts and their memories (0.5 world B, 5d); Grand Mother Silk's ending (0.5.1 world B); the Flea Festival's opening, Abandoned_town's memento, the Ant Queen's and Coral_Tower_01's deep memories (0.6 world B); Lost Lace's ending (0.6 world B, 6b B)
        Assert.Equal(entries.Count, entries.Select(e => e.Name).Distinct().Count());
        Assert.All(entries, e => Assert.True(e.Scenes.Count > 0 && e.Object != "" && e.Fsm != "" && e.Start.Count > 0, e.Name));
    }

    [Fact]
    public void An_entry_is_followed_unless_it_says_not() {
        var entries = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]},""" +
            """ {"name": "b", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"], "follow": false}]""");
        Assert.Equal(new[] { true, false }, entries.Select(e => e.Follow));
    }

    // Followed are the cutscenes proven in all four cases (bellhart_web is a wake-up, each player's own); each names the
    // state by which a hero nothing else gives back takes input again: the Widow's talk's End (her roar runs only in the
    // game that runs her), a shrine's Set Finished (a follow past its End); none for Greymoor's crash, whose
    // landing in Greymoor_01 gives each game's hero back; the Churchkeeper's End (a follower pressing on first);
    // the Seamstress's Talk End 3 and the Pinstress's Down To Idle, after their videos; a crest's End 2
    // a hit on a crest's setter at its first stab ends its interaction (CONVO_END_FORCED) and the FSM goes to Cancel,
    // giving only the setter back: a follower held since the follow's start is given back there
    [Fact]
    public void A_crest_cancelled_by_a_hit_gives_its_follower_back_at_Cancel() {
        Assert.Equal("Cancel", CutsceneCatalog.Load(Shipped).Single(e => e.Name == "crest_reaper").Cancel);
        var bare = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""");
        Assert.Null(bare[0].Cancel);
    }

    [Fact]
    public void A_crest_never_follows_into_its_memory() {
        Assert.Equal(new[] { "To Memory" }, CutsceneCatalog.Load(Shipped).Single(e => e.Name == "crest_reaper").Skip!);
        var bare = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""");
        Assert.Empty(bare[0].Skip!);
    }

    [Fact]
    public void The_followed_cutscenes_name_the_state_by_which_a_held_hero_is_given_back() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(new[] { "churchkeeper_intro", "greymoor_crash", "judge_gate", "mr_mushroom", "widow_intro", "widow_win", "widow_win/memory", "silk_heart_bellbeast",
                "silk_heart_bellbeast/memory", "shrine_silkspear",
                "shrine_swift_step", "shrine_silk_charge", "shrine_thread_storm", "shrine_cling_grip", "crest_beast",
                "crest_wanderer", "crest_reaper", "crest_toolmaster", "crest_shaman_tut04", "crest_shaman_tut05", "shrine_harpoon_dash", "drifters_cloak", "charge_slash", "needolin_deep_antqueen", "needolin_deep_coraltower", "needolin_deep_shellwood", "bellway_ride",
                "caravan_ride", "citadel_arrival", "first_sinner_intro", "double_jump", "silk_intro", "silk_heart_lacetower", "silk_heart_lacetower/memory", "silk_heart_wardboss", "silk_heart_wardboss/memory", "silk_ending", "flea_festival_intro",
                "abandoned_town_memento", "lace_ending", "bay_opening", "bay_engine", "bay_escape", "crest_seafarer",
                "bay_boat", "bay_boat_town", "bay_submersible",
                "captain_town", "captain_intro", "captain_beaten", "captain_shrine", "song_knight_wakes" },
            entries.Where(e => e.Follow).Select(e => e.Name));
        // (0.4 world Task 17) the Bell Beast's heart and its memory: each game's own Silk Heart Memory Return gives
        // its hero back; Shellwood_11b's deep memory (0.4 world Task 17 Step 4): the Flower Queen's own death in each
        // game (her corpse's Heart Death) brings its hero back
        // (0.6 world B, 6a B) the Ant Queen's deep memory (Ant_Queen) and Coral_Tower_01's, split out of needolin_memory
        // as Shellwood_11b's was
        // (0.7 sounds A, E1) Mr Mushroom's flight away (Cradle_Destroyed_Challenge_01): followed, each game keeping its
        // own hero; his last state gives no hero back
        Assert.Equal(new[] { "End", null, null, null, "End", null, null, null, null, "Set Finished", "Set Finished", "Set Finished", "Set Finished",
                "Set Finished", "End 2", "End 2", "End 2", "End 2", "End 2", "End 2", "Set Finished", "Talk End 3", "Down To Idle", null, null, null, null, null, null, null,
                "Return Control", "Silk Enter", null, null, null, null, null, "Start Festival", null, null, null, "Wake", null, "End 2",
                null, null, null,  // (0.7.3) a trip ends in another room, which gives the hero back
                "End", "Battle Start", "Activate Crest Shrine", "End 2", null },
            entries.Where(e => e.Follow).Select(e => e.Release));
        // (0.5.1 world B) her ending is the one cutscene a player's choice starts: the first game to choose decides
        // (0.6 world B, 6b B) and Lost Lace's: the first game to interact with her decides
        // (0.7.3) and a trip's: the place is the first rider's
        Assert.Equal(new[] { "silk_ending", "lace_ending", "bay_boat", "bay_boat_town", "bay_submersible" }, entries.Where(e => e.OneChoice).Select(e => e.Name));
        Assert.Null(CutsceneCatalog.Load("""[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""")[0].Release);
    }

    // (0.4 world Task 17 Step 4) The Widow's win: in the friend's game her FSM is SSMP's copy, off, so it follows none
    // of her states (widow-follow-p2: "is off: Hornet Dash not followed"); it goes into Memory_Needolin itself as hers
    // reaches To Memory Scene, and her memory's Memory Control is followed there
    [Fact]
    public void The_widows_win_enters_her_memory_in_a_game_whose_fsm_is_off() {
        var widow = CutsceneCatalog.Load(Shipped).Single(e => e.Name == "widow_win");
        Assert.Equal(new CutsceneEnter("To Memory Scene", "Memory_Needolin", "door_wakeOnGround"), widow.Enter);
        Assert.True(CutsceneEnter.Due(widow.Enter, "To Memory Scene", fsmOn: false));
        Assert.False(CutsceneEnter.Due(widow.Enter, "To Memory Scene", fsmOn: true));  // a game that runs her plays it itself
        Assert.False(CutsceneEnter.Due(widow.Enter, "Get Needolin", fsmOn: false));
        Assert.False(CutsceneEnter.Due(null, "To Memory Scene", fsmOn: false));
    }

    // (0.7.2) A video both see: a following game takes only its start from the leader's. Each player's own video then runs
    // to its own end or its own skip: the leader's Cinematic Ended or Next Scene would leave the room under a video that
    // still plays (its end alone puts the camera and the input back)
    [Fact]
    public void A_video_is_followed_from_its_start_only() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(new[] { "Gate Cinematic", "Cinematic Started", "Cinematic Ended", "Next Scene" },
            entries.Single(e => e.Name == "judge_gate").Skip);
        Assert.Equal(new[] { "Gate Cinematic", "Cinematic Ended", "Next Scene" },
            entries.Single(e => e.Name == "citadel_arrival").Skip);
    }

    // (0.7.2) The Citadel's arrival plays inside a door's room change, and its FSM alone goes nowhere: a following game's
    // player leaves by the same door, so Act 2's opening (song_20_entry) plays for them on the other side as well
    [Fact]
    public void The_citadels_arrival_takes_the_other_player_through_its_door() {
        Assert.Equal(new[] { "citadel_arrival" }, CutsceneCatalog.Load(Shipped).Where(e => e.ByDoor).Select(e => e.Name));
    }

    // (0.7.2) The double jump: the bird lands by the tuning fork and the scene moves its hero sideways alone, so a player
    // elsewhere in the room is brought there; the talk at the fork starts it too, past the Needolin's own start
    [Fact]
    public void The_double_jump_brings_the_other_player_to_the_fork_by_either_start() {
        var entries = CutsceneCatalog.Load(Shipped);
        // (0.7.3) and the bay's chapel: its fall ends only for a hero at the shrine; and the galleon's engine, whose blast
        // moves its hero sideways alone too
        Assert.Equal(new[] { "double_jump", "bay_opening", "bay_engine" }, entries.Where(e => e.Gather != null).Select(e => e.Name));
        Assert.Equal(new[] { "first_sinner_intro", "silk_intro" }, entries.Where(e => e.FightStarts).Select(e => e.Name));
        Assert.Equal(new[] { "Needolin Lock", "Fade Atmos" }, entries.Single(e => e.Name == "double_jump").Start);
    }

    // (0.3.21) A ride is its rider's: the other game shows what the room shows (the Bell Beast coming; the caravan
    // leaving) and keeps its own hero, never following the rider's own states (the map, the fling, the room change)
    [Fact]
    public void A_ride_is_followed_without_the_followers_hero() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(new[] { "mr_mushroom", "bellway_ride", "caravan_ride", "abandoned_town_memento", "song_knight_wakes" }, entries.Where(e => e.KeepsHero).Select(e => e.Name));
        var beast = entries.Single(e => e.Name == "bellway_ride");
        Assert.Equal(new[] { "Appear Delay" }, beast.Start);
        Assert.Subset(beast.Skip!.ToHashSet(), new[] { "Open map", "Fade", "Hero Jump", "Hero Fire", "Jump Sing",
            "Time Passes", "Go To Stag Cutscene" }.ToHashSet());
        Assert.Empty(beast.LeaveAt!);
        Assert.Equal(new[] { "Sound With", "Sound Without" }, entries.Single(e => e.Name == "caravan_ride").LeaveAt);
        var bare = CutsceneCatalog.Load(
            """[{"name": "a", "scenes": ["R"], "object": "O", "fsm": "F", "start": ["S"]}]""");
        Assert.False(bare[0].KeepsHero);
        Assert.Empty(bare[0].LeaveAt!);
    }

    // (0.7.4) the broken Second Sentinel, given her heart by one player, wakes and leaves on every screen; the giver's own
    // steps stay the giver's. Her row alone: every other scene plays as before
    [Fact]
    public void Only_the_woken_knights_scene_leaves_the_givers_steps_out() =>
        Assert.Equal(new[] { "song_knight_wakes" }, CutsceneCatalog.Load(Shipped).Where(e => e.RoomPart).Select(e => e.Name));

    [Theory]
    [InlineData("RunDialogue", null, true)]
    [InlineData("DisplayNPCTitle", null, true)]
    [InlineData("HideNPCTitle", null, true)]
    [InlineData("Tk2dPlayAnimation", "Hero", true)]
    [InlineData("Tk2dPlayAnimationWithEvents", "Hero", true)]
    [InlineData("ActivateGameObject", "CamLock Meet", true)]
    [InlineData("Tk2dPlayAnimation", null, false)] // her own
    [InlineData("ActivateGameObject", "Unlock Flash", false)]
    [InlineData("EndDialogue", null, true)] // RoomPart closes this player's own talk with her
    [InlineData("ActivateInteractible", null, false)]
    public void The_givers_steps_are_the_talk_the_hero_and_the_camera(string action, string? target, bool givers) =>
        Assert.Equal(givers, CutsceneCatalog.IsGivers(action, target));

    // (0.5 world B Task 4) Act 2's scenes from its rooms' dumps (NOTES 703 and 704): six story, intro and ability
    // scenes and the tube, a new kind of travel. Listed for the cutscene probe, and followed by no game until the probe
    // shows them in all four cases, as Act 1's were; each plays only in rooms the act table gives Act 2.
    // (0.5 enemies B) The First Sinner's intro is followed: unfollowed, the setter's hero stayed held in Shoot Down
    // whenever the other game ran the room, as there she is a copy of that game's idle First Weaver and never lands;
    // followed, the game that runs her tells her landing (boss_tells), as the leader's own copy never lands
    [Fact]
    public void Act_2s_scenes_are_listed_unfollowed_until_the_probe_has_seen_them() {
        var act2 = new[] { "citadel_arrival", "song_20_entry", "lace_tower_arrival", "double_jump",
            "silk_intro", "tube_ride", "silk_heart_lacetower", "silk_heart_wardboss" };
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(act2, entries.Select(e => e.Name).Where(act2.Contains));
        // (0.7.1 World, S34) Lace's heart and the Ward boss's are followed since LaceHeart brings them out in every
        // game in the room
        Assert.All(entries.Where(e => act2.Contains(e.Name) && e.Name is not ("citadel_arrival" or "double_jump" or "silk_intro" or "silk_heart_lacetower" or "silk_heart_wardboss")),
            e => Assert.False(e.Follow, e.Name));
        Assert.True(entries.Single(e => e.Name == "silk_heart_lacetower").OneReward);
        Assert.True(entries.Single(e => e.Name == "silk_heart_wardboss").OneReward);
        // (0.5 enemies B) Silk's intro is followed too, for her First Sinner's reason: its Silk Enter sends BEGIN to
        // Silk Boss, off in a game that does not run her, and her Begin gives the hero back; a game that does not run
        // her gives its hero back at Silk Enter (Release)
        var silk = entries.Single(e => e.Name == "silk_intro");
        Assert.True(silk.Follow);
        Assert.Equal("Silk Enter", silk.Release);
        var sinner = entries.Single(e => e.Name == "first_sinner_intro");
        Assert.True(sinner.Follow);
        // her landing is the game that runs her's to tell (CutsceneRun); her roar in each game gives its hero back
        Assert.Equal(new[] { "Intro Land" }, sinner.BossTells);
        Assert.Equal(new[] { "Break Out", "Shoot Down" }, sinner.TakenOver);
        Assert.All(entries.Where(e => e != sinner), e => Assert.Empty(e.TakenOver ?? []));  // hers alone: no other scene is played again
        Assert.Empty(entries.Single(e => e.Name == "shrine_silkspear").BossTells!);
        Assert.Equal(new[] { "door_cutsceneEndLaceTower", "Boss Scene/Silk Heart" },
            CutsceneCatalog.InRoom(entries, "Song_Tower_01").Select(e => e.Object));
        Assert.Equal(new[] { "Arborium_Tube", "Bellway_City", "Song_01b", "Song_Enclave_Tube", "Tube_Hub", "Under_22" },
            entries.Single(e => e.Name == "tube_ride").Scenes);
    }

    // (0.7.3) The Pirate Captain's talks and shrine are his children, whose machines run in every game: in a game that does
    // not run him, SSMP's copy at the scene's root has the live ones
    [Theory]
    [InlineData("Boss Scene Control/Boss Scene/Bay Pirate Boss/Final Defeat NPC", true)]
    [InlineData("Bay Pirate Boss(Clone)/Final Defeat NPC", true)]
    [InlineData("Bay Pirate Boss(Clone)/Final Intro NPC", false)]
    [InlineData("Battle Scene/Wave 4/Bay Pirate Boss/Final Defeat NPC", false)]
    [InlineData("Final Defeat NPC", false)]
    public void A_scene_on_a_boss_is_found_on_its_copy_too(string path, bool found) {
        var talk = CutsceneCatalog.Load(Shipped).Single(e => e.Name == "captain_beaten");
        Assert.Equal(found, CutsceneCatalog.IsAt(talk, path));
        Assert.False(CutsceneCatalog.IsAt(talk with { OnCopy = false }, "Bay Pirate Boss(Clone)/Final Defeat NPC"));
    }

    [Fact]
    public void The_captains_four_scenes_are_followed_and_give_the_hero_back() {
        var his = CutsceneCatalog.Load(Shipped).Where(e => e.OnCopy).ToList();
        Assert.Equal(new[] { ("captain_town", "End"), ("captain_intro", "Battle Start"),
            ("captain_beaten", "Activate Crest Shrine"), ("captain_shrine", "End 2") }, his.Select(e => (e.Name, e.Release!)));
        Assert.All(his, e => Assert.True(e.Follow));
        // each player closes the crest's message on their own: a friend is neither held by the other's nor cut off
        Assert.Equal(new[] { "To Memory", "Reload Scene" }, his.Single(e => e.Name == "captain_shrine").Skip);
    }

    [Fact]
    public void A_rooms_entries_are_those_naming_it() {
        var entries = CutsceneCatalog.Load(Shipped);
        Assert.Equal(new[] { "bellhart_arrival", "bellhart_web" }, CutsceneCatalog.InRoom(entries, "Belltown").Select(e => e.Name));
    }
}
