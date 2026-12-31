using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class TakeoverStatesTests {
    // (0.6 enemies A) Clover_18's Dragonfly Large taken over in Move Pos: Node Index 1 of its Nodes' 4 children
    [Theory]
    [InlineData(1, 4, 1)]
    [InlineData(0, 4, 0)]
    [InlineData(3, 4, 3)]
    public void A_carried_index_picks_that_child(int index, int count, int expected) =>
        Assert.Equal(expected, TakeoverStates.ChildPick(index, count));

    // an index outside the children (a parent with fewer, or none) picks nothing: the variable stays None, as before
    [Theory]
    [InlineData(4, 4)]
    [InlineData(-1, 4)]
    [InlineData(0, 0)]
    public void An_index_outside_the_children_picks_none(int index, int count) =>
        Assert.Null(TakeoverStates.ChildPick(index, count));

    // Coral_02's Pilgrim BellThrower at the takeover (probe_room_cycles, 2026-11-14): its Patrol's walk refused
    [Fact]
    public void Unitys_refused_coroutine_line_is_a_refusal() => Assert.True(TakeoverStates.RefusedCoroutine(
        "Coroutine 'DoCoroutine' couldn't be started because the the game object 'Pilgrim BellThrower' is inactive!"));

    // (0.4) a coroutine started from code, not by name: Unity's line names no coroutine (Bone_01's Bone Goomba, its
    // Crawler walk refused at the takeover; probe_takeover_fly, 2026-11-16_104015), and the goomba stood still
    [Fact]
    public void Unitys_refusal_of_an_unnamed_coroutine_is_a_refusal() => Assert.True(TakeoverStates.RefusedCoroutine(
        "Coroutine couldn't be started because the the game object 'Bone Goomba (1)' is inactive!"));

    [Fact]
    public void Another_error_is_not_a_refusal() => Assert.False(TakeoverStates.RefusedCoroutine(
        "NullReferenceException: Object reference not set to an instance of an object"));

    // a line that only names a coroutine is not Unity's refusal
    [Fact]
    public void A_coroutine_line_that_was_not_refused_is_not_a_refusal() => Assert.False(TakeoverStates.RefusedCoroutine(
        "Coroutine 'DoCoroutine' started"));

    // (0.4) Aqueduct_03's Swamp Mosquito Skinny: Pause, then "Start at Node?" (sets its Idle Point and Fly Target free),
    // then Init State; taken over without it, it flew at its own child
    [Fact]
    public void A_mosquitos_start_at_node_runs_with_the_init_states() =>
        Assert.True(TakeoverStates.InitsLikeDeparents("start at node?"));

    // its other states run as the host's game sends them
    [Theory]
    [InlineData("init state")]
    [InlineData("start idle")]
    [InlineData("idle dart")]
    [InlineData("get node")]
    public void A_mosquitos_other_states_do_not(string state) => Assert.False(TakeoverStates.InitsLikeDeparents(state));

    // (0.5) Cog_08's Song Automaton Fly Spike: Control's Init waits a frame, then Deparent sets its Patrol and Start Point
    // free; taken over without it, it stood still or flew at its own child
    // and (0.7.4) Cog_05's background ones, which flew out of the room the same way (NOTES 4155)
    [Theory]
    [InlineData("Song Automaton Fly Spike")]
    [InlineData("Song Automaton Fly Spike BG")]
    public void A_fly_spikes_control_deparent_runs_with_the_init_states(string entity) =>
        Assert.True(TakeoverStates.InitsLikeDeparents("deparent", "Control", entity));

    // (0.7.3) Bay_Treasure_Island's Cannons, called again and again by their captain: Summon Init gives them the corpse
    // each death leaves, a frame after the room is there; the friend, 1.6 s later in, never got it (NOTES 3686)
    [Fact]
    public void A_called_pirates_summon_init_runs_with_the_init_states() =>
        Assert.True(TakeoverStates.ReadiesCalled("summon init", true));

    // every other pirate has the state too and never goes there; a called one's other states run as they are sent
    [Theory]
    [InlineData("summon init", false)]
    [InlineData("summon ready", true)]
    [InlineData("spawn corpse", true)]
    public void No_other_pirate_and_no_other_state_of_a_called_one_does(string state, bool called) =>
        Assert.False(TakeoverStates.ReadiesCalled(state, called));

    // the other Deparents stay as they were: the Handmaiden's Silk Suck, Cradle_03's hands; and the Fly
    // Spike's other states run as the host's game sends them
    [Theory]
    [InlineData("deparent", "Silk Suck", "Song Handmaiden")]
    [InlineData("deparent", "Hand Control", "Hand L")]
    [InlineData("pick destination", "Control", "Song Automaton Fly Spike")]
    [InlineData("start", "Control", "Song Automaton Fly Spike")]
    public void Other_deparents_and_the_fly_spikes_other_states_do_not(string state, string fsm, string entity) =>
        Assert.False(TakeoverStates.InitsLikeDeparents(state, fsm, entity));

    // (0.5) Cog_08's Fly Spike (6), taken over in To Patrol V with no Destination (a GameObject variable the takeover
    // does not carry): set as its Pick Destination would, from Returning
    [Theory]
    [InlineData("Song Automaton Fly Spike", true, "Start Point")]
    [InlineData("Song Automaton Fly Spike", false, "Patrol Point")]
    [InlineData("Song Automaton Fly Spike BG", true, "Start Point")]
    [InlineData("Song Automaton Fly Spike BG", false, "Patrol Point")]
    public void A_fly_spikes_destination_comes_from_returning(string entity, bool returning, string from) =>
        Assert.Equal(from, TakeoverStates.DestinationFrom("Control", entity, returning));

    // no other enemy's or FSM's
    [Theory]
    [InlineData("Control", "Song Automaton Fly")]
    [InlineData("Silk Suck", "Song Automaton Fly Spike")]
    [InlineData("Control", "Swamp Mosquito Skinny")]
    public void No_other_destination_is_set(string fsm, string entity) =>
        Assert.Null(TakeoverStates.DestinationFrom(fsm, entity, true));

    // a copy's and a numbered object's name both read as the kind
    [Theory]
    [InlineData("Song Automaton Fly Spike (6)(Clone)")]
    [InlineData("Song Automaton Fly Spike (8)")]
    [InlineData("Song Automaton Fly Spike")]
    public void Base_name_drops_the_clone_and_the_number(string name) =>
        Assert.Equal("Song Automaton Fly Spike", TakeoverStates.BaseName(name));

    // a clip the copy still plays, in a state that does not wait on its events: on from the copy's frame
    [Fact]
    public void A_clip_the_copy_still_plays_goes_on_from_the_copys_frame() =>
        Assert.Equal(3, TakeoverStates.PlayOnFrame(true, 3, 12, false));

    // (0.4) Bone_East_24's Fields Flyer held in Call Rise (it moves on at the Call clip's frame-3 event) while its
    // copy, still playing, is at frame 5: played on from there the event never comes, so the clip plays again
    [Fact]
    public void A_clip_the_copy_still_plays_past_the_states_event_plays_again() =>
        Assert.Equal(0, TakeoverStates.PlayOnFrame(true, 5, 8, true));

    // a copy whose clip has ended, in a state that does not wait on its events: its last frame, as before
    [Fact]
    public void A_clip_the_copy_has_ended_stays_on_its_last_frame() =>
        Assert.Equal(11, TakeoverStates.PlayOnFrame(false, 11, 12, false));

    // (0.4) Bone_East_24's Fields Flyer held in Call Rise, its copy's Call clip ended at frame 7 of 8: Call Rise
    // moves on at a frame event of that clip, so it plays again from the start
    [Fact]
    public void A_clip_the_copy_has_ended_plays_again_where_the_state_waits_on_its_events() =>
        Assert.Equal(0, TakeoverStates.PlayOnFrame(false, 7, 8, true));

    // (0.7 sounds A, NOTES 2080) the Conchflies' Driller A taken over in Air Antic1 D (it moves on at Drill Antic's
    // frame event, before the clip's loop section) while its copy plays in that loop: started at the loop it never
    // moved on (fix-p1-31, p1-43, p2-46; probe_clip_takeover), so a loop-section clip goes from frame 0 there too
    [Fact]
    public void A_loop_section_clip_plays_from_its_frame_where_the_state_waits_on_its_events() =>
        Assert.True(TakeoverStates.PlaysFromFrame(false, true, true));

    // a loop-section clip in a state that does not wait on its events: from its loop's start, as before
    [Fact]
    public void A_loop_section_clip_in_a_state_not_waiting_on_it_loops_as_before() =>
        Assert.False(TakeoverStates.PlaysFromFrame(false, true, false));

    // a play-once clip goes from its frame (PlayOnFrame), whatever the state waits on; a looping clip never does
    [Fact]
    public void A_play_once_clip_plays_from_its_frame_and_a_loop_does_not() {
        Assert.True(TakeoverStates.PlaysFromFrame(true, false, false));
        Assert.False(TakeoverStates.PlaysFromFrame(false, false, true));
    }

    // the original's clip of that name is shorter than the copy's frame
    [Fact]
    public void A_frame_past_the_clip_is_its_last() => Assert.Equal(7, TakeoverStates.PlayOnFrame(true, 10, 8, false));

    // (0.4) Ant_08's Bone Hunter Child taken over in Enter Fall, drawn in its copy: the init states hid the original
    // (its Dormant's SetMeshRenderer off), and Enter Fall never shows it again
    [Fact]
    public void An_original_hidden_by_its_init_states_is_drawn_as_its_copy() => Assert.True(TakeoverStates.Drawn(true, false));

    // a copy the runner's game had hidden (a Child still in Jump In Ready): the original stays hidden
    [Fact]
    public void An_original_whose_copy_was_hidden_stays_hidden() => Assert.False(TakeoverStates.Drawn(false, true));

    // (0.6 enemies A) a Black Thread Core's whip sign state: its copy never ran it, so where the core faces left the
    // friend's whip box stood mirrored through the core (Ant_05b 69 of 69 samples apart, up to 6.7 units)
    [Theory]
    [InlineData("Black_Thread_Core")]
    [InlineData("Black_Thread_Core_Citadel")]
    public void A_thread_cores_whip_sign_state_runs_with_the_init_states(string entity) =>
        Assert.True(TakeoverStates.InitsLikeDeparents("abyss whip match scale sign", "FSM", entity));

    [Theory]
    [InlineData("whip", "FSM", "Black_Thread_Core")]
    [InlineData("abyss whip match scale sign", "Control", "Black_Thread_Core")]
    [InlineData("abyss whip match scale sign", "FSM", "Abyss Shot Attack")]
    public void Its_other_states_and_other_objects_do_not(string state, string fsm, string entity) =>
        Assert.False(TakeoverStates.InitsLikeDeparents(state, fsm, entity));

    // the state leaves at its SendEventByScale for a core facing right (FINISHED), and runs on to the match facing left
    // (no event); the Bloom Shooter's Init sends L or R either way
    [Theory]
    [InlineData(1f, "FINISHED", null, true)]
    [InlineData(-1f, "FINISHED", null, false)]
    [InlineData(-1f, "L", "R", true)]
    [InlineData(1f, null, "", false)]
    public void A_scale_event_leaves_its_state_when_it_names_an_event(float scale, string? positive, string? negative,
        bool leaves) => Assert.Equal(leaves, TakeoverStates.ScaleEventLeaves(scale, positive, negative));

    // (0.7 sounds A, NOTES 2146) the Conchflies' Driller A taken over in Stomp Aim (no clip of its own) with its copy's
    // Drill Antic started in its loop; Air Antic1 D then asks for Drill Antic, which tk2d's Play does not restart while
    // it plays, so its frame-10 event never came (probe_stomp_clip, 3 of 3)
    [Fact]
    public void The_takeovers_clip_asked_for_again_while_it_plays_replays() =>
        Assert.True(TakeoverStates.ReplaysTakenClip(marked: "Drill Antic", playing: "Drill Antic", isPlaying: true,
            asked: "Drill Antic"));

    // another clip asked for, or another playing, or it stopped, or no mark: tk2d's own Play decides, as before
    [Theory]
    [InlineData("Drill Antic", "Drill Antic", true, "Spit Antic")]
    [InlineData("Drill Antic", "ShootEmerge", true, "Drill Antic")]
    [InlineData("Drill Antic", "Drill Antic", false, "Drill Antic")]
    [InlineData(null, "Drill Antic", true, "Drill Antic")]
    public void Anything_else_plays_as_before(string? marked, string? playing, bool isPlaying, string? asked) =>
        Assert.False(TakeoverStates.ReplaysTakenClip(marked, playing, isPlaying, asked));

    // (0.7.1 hits, K5) a Jailer taken over while it holds the leaving player lets go: every state of its catch, in the
    // order its Control runs them (Bone_East_04c's dump)
    [Theory]
    [InlineData("Catch Start")]
    [InlineData("Catch Land")]
    [InlineData("Catch Recover")]
    [InlineData("Catch Recover 2")]
    [InlineData("Caught")]
    [InlineData("Rune Flash 1")]
    [InlineData("Rune Flash 2")]
    [InlineData("Rune Flashing")]
    [InlineData("Rune Explode")]
    [InlineData("Capture Flash")]
    [InlineData("Wipe")]
    [InlineData("Audio Cut")]
    [InlineData("Is Cursed?")]
    [InlineData("Pause")]
    [InlineData("Record if Challenge Heard")]
    [InlineData("Start Caged Sequence")]
    public void A_jailer_taken_over_mid_catch_lands_its_stomp(string state) =>
        Assert.Equal("Stomp Land", TakeoverStates.AfterCatch(state, _ => true));

    // (0.7.4) the Widow's To Memory Scene loads the memory of the player who bound her: woken in the game that takes her
    // room over, she took a dead friend in, for good (widow_memory; NOTES 322, 4266). At any state before it she goes on,
    // for a player whose friend dropped out in the bind
    [Fact]
    public void The_widows_end_goes_with_its_runner() {
        Assert.True(TakeoverStates.WentWithItsRunner(EntityType.Widow, "To Memory Scene"));
        foreach (var state in new[] { "Can Bind", "Bind", "Rebind Ready", "Fade", "Get Needolin", "Idle", "", null }) {
            Assert.False(TakeoverStates.WentWithItsRunner(EntityType.Widow, state));
        }

        Assert.False(TakeoverStates.WentWithItsRunner(EntityType.Pinstress, "To Memory Scene"));
    }

    // its own moves go on as they were, and another enemy's Pause or Wipe is not a catch
    [Fact]
    public void Only_a_catch_is_let_go() {
        foreach (var state in new[] { "Stomp", "Stomp Land", "Recover", "Idle", "Walk", "Uncatch", "Save Death", "" }) {
            Assert.Null(TakeoverStates.AfterCatch(state, _ => true));
        }

        Assert.Null(TakeoverStates.AfterCatch("Pause", name => name != "Start Caged Sequence"));
        Assert.Null(TakeoverStates.AfterCatch("Pause", name => name != "Stomp Land"));
    }

    // (0.7.3) a Clam Goomba taken over as the player it held left: Chomp puts "Hero" in its mouth each frame and Throw Hero
    // hurts it, in the game that takes over a player it never caught
    [Theory]
    [InlineData("Grab Start")]
    [InlineData("Grabbed")]
    [InlineData("Chomp")]
    [InlineData("Throw Hero")]
    public void A_goomba_taken_over_mid_hold_spits(string state) {
        Assert.Equal("Spit Anim", TakeoverStates.AfterCatch(state, name => name is "Throw Hero If Grabbed" or "Spit Anim"));
        Assert.Null(TakeoverStates.AfterCatch(state, name => name == "Spit Anim"));  // another enemy's Throw Hero
    }

    // Rune Flashing's AddHP 9999 comes off (the near run read 64, then 10063); a health without it stays
    [Theory]
    [InlineData(10063, 64)]
    [InlineData(64, 64)]
    [InlineData(0, 0)]
    public void A_let_go_jailer_has_its_own_health(int hp, int expected) =>
        Assert.Equal(expected, TakeoverStates.HealthAfterCatch(hp));

    // Moorwing's scene saved "Init" (its start state); another's start is a Pause before Init
    [Theory]
    [InlineData("Init", "Init", true)]
    [InlineData("Pause", "Pause", true)]
    [InlineData("Init", "Pause", true)]
    [InlineData("Initiate", "Pause", true)]
    [InlineData("Idle", "Init", false)]
    [InlineData("Pause", "Init", false)]
    [InlineData("Fighting", "Init", false)]
    public void An_unsent_fsm_still_starting_up_starts_over(string state, string start, bool expected) =>
        Assert.Equal(expected, TakeoverStates.StartsOver(state, start));

    // Current Target by the FSM's own SetGameObject sources (every machine with one, the 546 dumps): a Citadel pilgrim's
    // Target Hero and Custom Target (Song_08's Song Reed holds the merchant), a Bone Hunter Child's Pause, a Bone Hunter's
    // Opponent?; Song_02's Target Cursor finds its own and never takes the hero
    [Theory]
    [InlineData("Hero,Custom Target", false, "Hero")]
    [InlineData("Hero,Custom Target", true, "Custom Target")]
    [InlineData("Hero", false, "Hero")]
    [InlineData("Hero", true, "Hero")]
    [InlineData("Opponent,Hero", false, "Hero")]
    [InlineData("", true, null)]
    public void An_empty_target_is_filled_as_its_own_fsm_picks_it(string sources, bool custom, string? expected) =>
        Assert.Equal(expected, TakeoverStates.TargetFrom(sources.Split(','), custom));

    // Garmond's Target: the hero in his spar (Library_09), but not where he fights for the players (Hero Battle off), nor
    // on his walk back to his place once he has given the spar up
    [Theory]
    [InlineData("Control", "Garmond Fighter", true, "Chase Target", true)]
    [InlineData("Control", "Garmond Fighter", true, "Stomp", true)]
    [InlineData("Control", "Garmond Fighter", false, "Chase Target", false)]
    [InlineData("Control", "Garmond Fighter", true, "Cit WalkTo", false)]
    [InlineData("Dialogue", "Garmond Fighter", true, "Chase Target", false)]
    [InlineData("Control", "Garmond Black Threaded Fighter", true, "Chase Target", false)]
    public void Garmond_taken_over_in_his_spar_fights_the_hero(
        string fsm, string entity, bool heroBattle, string state, bool expected
    ) => Assert.Equal(expected, TakeoverStates.SparsHero(fsm, entity, heroBattle, state));

    // A copy no scene host ever spoke for: its original's own state, off (a later wave) or on (Moorwing's scene)
    [Theory]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, false)]
    public void An_original_no_scene_host_spoke_for_is_on_as_its_own_scene_has_it(bool copy, bool own, bool unknown,
        bool expected) => Assert.Equal(expected, TakeoverStates.ActiveAtTakeover(copy, own, unknown));

    // An Aspid Collector's Next Point at a takeover: the nearest of its route's points
    [Fact]
    public void The_nearest_route_point_is_picked_and_none_without_points() {
        Assert.Equal(1, TakeoverStates.NearestPoint([(0f, 0f), (10f, 1f), null, (20f, 0f)], 9f, 0f));
        Assert.Equal(3, TakeoverStates.NearestPoint([null, (10f, 10f), null, (2f, 2f)], 0f, 0f));
        Assert.Null(TakeoverStates.NearestPoint([null, null], 0f, 0f));
    }

    // A Swamp Mosquito's Home Marker is made at a takeover (its Control alone)
    [Theory]
    [InlineData("Control", "Swamp Mosquito", true)]
    [InlineData("Control", "Swamp Mosquito Skinny", false)]
    [InlineData("Other", "Swamp Mosquito", false)]
    public void A_swamp_mosquitos_home_is_made_at_a_takeover(string fsm, string entity, bool expected) =>
        Assert.Equal(expected, TakeoverStates.MakesHome(fsm, entity));

    // Its home is where it began, or the node it was sent to when it began parked left of the room (x below 0)
    [Theory]
    [InlineData(112f, 61f, 0f, 0f, 112f, 61f)]
    [InlineData(-20f, 31.3f, 33f, 60f, 33f, 60f)]
    [InlineData(-9.9f, 96.4f, 0f, 0f, -9.9f, 96.4f)] // in a battle not begun: no node yet
    public void A_mosquitos_home_is_its_node_when_it_began_parked(float x, float y, float nodeX, float nodeY, float homeX, float homeY) =>
        Assert.Equal((homeX, homeY), TakeoverStates.HomeOf((x, y), (nodeX, nodeY)));

    // Abyss_05's Gloomfly cocoons: a closed one's new flies are this game's spawns, a broken one's would be a second fly
    [Theory]
    [InlineData("Control", "Gloomfly Cocoon S", "Idle", "Report")]
    [InlineData("Control", "Gloomfly Cocoon L", "Hatch Antic", "Report")]
    [InlineData("Control", "Gloomfly Cocoon L", "Break", "Remove")]
    [InlineData("Control", "Gloomfly", "Follow", "NotOne")]
    [InlineData("Detect Grab", "Gloomfly Cocoon S", "Idle", "NotOne")]
    public void A_taken_over_cocoon_brings_out_no_second_fly(string fsm, string name, string state, string expected) =>
        Assert.Equal(expected, TakeoverStates.FliesOf(fsm, name, state).ToString());

    // What a takeover's entered states create is reported as a spawn (Song_03's Song Reed's Handmaiden)
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void A_takeovers_created_object_is_reported_as_a_spawn(bool takingOver, bool created, bool expected) =>
        Assert.Equal(expected, TakeoverStates.ReportsSpawnAtTakeover(takingOver, created));

    // A Lightbearer finds its Scrollkeeper at a takeover (its Control alone)
    [Theory]
    [InlineData("Control", "Lightbearer", true)]
    [InlineData("Control", "Scrollkeeper", false)]
    [InlineData("Other", "Lightbearer", false)]
    public void A_lightbearer_finds_its_keeper_at_a_takeover(string fsm, string entity, bool expected) =>
        Assert.Equal(expected, TakeoverStates.FindsKeeper(fsm, entity));

    // An unparented copy that was off under a parent that is off shows only the parent: its original is as the scene
    // has it (Song_27's Enemy Group). A copy that was on, a parent that is on, a copy that keeps its parent and a battle
    // wave's member keep today's rule
    [Theory]
    [InlineData(false, true, false, false, true)]
    [InlineData(true, true, false, false, false)]
    [InlineData(false, false, false, false, false)]
    [InlineData(false, true, true, false, false)]
    [InlineData(false, true, false, true, false)]
    public void An_original_under_an_off_parent_is_on_as_its_own_scene_has_it(bool copy, bool parentOff,
        bool hasParent, bool inWave, bool expected) =>
        Assert.Equal(expected, TakeoverStates.OwnUnderOffParent(copy, parentOff, hasParent, inWave));

    // (0.7.3) The Pirate Captain stood on in the second player's game after the crest: the room loaded again while the
    // other player was still in it, so its stored state was of the fight before. The game that takes the room over says
    // he is off, as his scene is there. One already off, one that is on, one that keeps its parent and a wave's member
    // are left out
    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, false, false, true, false)]
    public void A_game_that_takes_over_tells_an_enemy_its_own_scene_keeps_off(bool copy, bool on, bool hasParent,
        bool inWave, bool expected) =>
        Assert.Equal(expected, TakeoverStates.TellsOff(copy, on, hasParent, inWave));

    // Signis tells the arena of his death by his Boss Scene; his fight never ended after a takeover (Dock_09, 2026-12-19)
    [Fact]
    public void Signis_finds_his_boss_scene_again_at_a_takeover() {
        Assert.True(TakeoverStates.FindsBossScene("Control", "Dock Guard Thrower"));
        Assert.False(TakeoverStates.FindsBossScene("Stun Control", "Dock Guard Thrower"));
        Assert.False(TakeoverStates.FindsBossScene("Control", "Dock Guard Slasher"));
    }

    // (0.7.1 hits) a Farmer Wisp's fireballs ask its Wisp Fireball Master before each attack; never found after a takeover
    [Fact]
    public void A_farmer_wisp_finds_its_fireball_master_again_at_a_takeover() {
        Assert.True(TakeoverStates.FindsFireballMaster("Control", "Farmer Wisp"));
        Assert.True(TakeoverStates.FindsFireballMaster("Control", "Farmer Wisp Immolater Variant"));
        Assert.False(TakeoverStates.FindsFireballMaster("Control", "Farmer Wisp BG"));
        Assert.False(TakeoverStates.FindsFireballMaster("Shove From Hero", "Farmer Wisp"));
    }

    // (0.7.1 hits) the Fourth Chorus's head's bomb hurts Self and stuns Golem; both never found after a takeover
    [Fact]
    public void The_fourth_chorus_head_finds_its_golem_again_at_a_takeover() {
        Assert.True(TakeoverStates.FindsGolem("Receive Explosion Dmg", "SG_head"));
        Assert.False(TakeoverStates.FindsGolem("Phase Control", "SG_head"));
        Assert.False(TakeoverStates.FindsGolem("Receive Explosion Dmg", "song_golem"));
    }

    // (0.7.1 hits) a Slab Jailer's copy catching this game's own hero: the scene host's clips and steps for it are left out
    [Theory]
    [InlineData("Catch Start", true, true)]
    [InlineData("Start Caged Sequence", true, true)]
    [InlineData("Pause", false, false)]  // another enemy's Pause: no cage in its FSM
    [InlineData("Stomp", true, false)]
    [InlineData(null, true, false)]
    [InlineData("Chomp", true, false)]  // a Gloomfly's
    public void A_copy_runs_its_own_catch_only_in_one(string? state, bool cages, bool expected) =>
        Assert.Equal(expected, TakeoverStates.RunsOwnCatch(state, name => cages && name == "Start Caged Sequence"));

    // (0.7.4) a Gloomfly's copy holding this game's own hero, and a fly taken over as the player it held left
    [Theory]
    [InlineData("Grab Start", true)]
    [InlineData("Capture", true)]
    [InlineData("Capture Rise", true)]
    [InlineData("Do Struggle", true)]
    [InlineData("Chomp", true)]
    [InlineData("Chomp End", true)]
    [InlineData("Attack", false)]
    [InlineData("Die", false)]  // its death is the room's
    [InlineData("End", false)]
    public void A_gloomfly_holds_this_games_hero_by_itself_and_flies_on_when_taken_over(string state, bool holds) {
        Assert.Equal(holds, TakeoverStates.RunsOwnCatch(state, name => name is "Capture Rise" or "Do Struggle"));
        Assert.Equal(holds ? "Follow" : null, TakeoverStates.AfterCatch(state, name => name is "Capture Rise" or "Do Struggle"));
        Assert.False(TakeoverStates.RunsOwnCatch(state, _ => false));  // another enemy's state of that name
    }

    // (0.7.4) Aqueduct_07's Swamp Barnacle, taken over as the player it held left: it pulled up and ate the next one
    [Theory]
    [InlineData("Capture Hero", true)]
    [InlineData("Suck Up", true)]
    [InlineData("Struggle", true)]
    [InlineData("Escape", true)]  // it lets the hero go once more
    [InlineData("Grab", true)]
    [InlineData("Chew Damage", true)]
    [InlineData("Kill Hornet", true)]
    [InlineData("Throw Hero", true)]
    [InlineData("Suck Up Object", false)]  // a bomb, no player
    [InlineData("Ungrab", false)]  // its death is the room's
    [InlineData("Idle", false)]
    public void A_barnacle_taken_over_with_a_player_in_its_hold_draws_its_tendril_back(string state, bool holds) {
        Assert.Equal(holds ? "Reset Tendril" : null, TakeoverStates.AfterCatch(state, name => name is "Suck Up" or "Reset Tendril"));
        Assert.Null(TakeoverStates.AfterCatch(state, name => name == "Reset Tendril"));  // another enemy's
    }

    // (0.7.1 looks) Bone_East_25's Bone Hunter Throw: its own Init had set its Guard Range free, the takeover's replay
    // found none under it, and dug in it waited for that range for good
    [Theory]
    [InlineData(true, true, false, true)]  // the replay finds none: the one it holds stays
    [InlineData(true, true, true, false)]  // found again: the replay's
    [InlineData(true, false, false, false)]  // it never had one
    [InlineData(false, true, false, false)]  // a copy's init, or a replay of the room host's action: empty, as before
    public void A_takeovers_find_that_finds_nothing_keeps_what_was_held(bool takeover, bool held, bool found, bool kept) =>
        Assert.Equal(kept, TakeoverStates.KeepsHeld(takeover, held, found));
}
