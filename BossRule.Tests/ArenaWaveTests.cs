using Xunit;

namespace BossRule.Tests;

public class ArenaWaveTests {
    // Slab_16's cloaked fight: the host's Wave 5 - Item (index 4) came 9 ms before its win; this game was on 3
    [Fact]
    public void A_last_wave_that_came_with_the_win_starts_before_the_end() =>
        Assert.Equal(new[] { 4 }, ArenaWave.AtEnd(true, 3, 4));

    [Fact]
    public void Every_wave_behind_the_hosts_starts_in_order() =>
        Assert.Equal(new[] { 3, 4 }, ArenaWave.AtEnd(true, 2, 4));

    [Fact]
    public void An_arena_caught_up_starts_nothing_at_the_end() => Assert.Empty(ArenaWave.AtEnd(true, 4, 4));

    // the friend late: its arena never started here, so the win only opens it
    [Fact]
    public void An_arena_never_started_here_starts_nothing_at_the_end() => Assert.Empty(ArenaWave.AtEnd(false, -1, 4));

    // Bone_01 with the friend outside: the host's arena started, the friend's never did (0.3.21 Part C)
    [Fact]
    public void A_host_arena_that_started_starts_this_one() => Assert.Equal(WaveStep.Start, ArenaWave.For(false, false, -1, 0));

    // Bone_01 with both in: the friend's waves counted SSMP's hidden originals and stopped at wave 3
    [Fact]
    public void A_wave_behind_the_hosts_starts_the_next() => Assert.Equal(WaveStep.Wave, ArenaWave.For(true, false, 2, 3));

    // its wave started here but its start delay has not set currentWave: started once only
    [Fact]
    public void A_wave_started_here_is_not_started_again() => Assert.Equal(WaveStep.None, ArenaWave.For(true, false, 3, 3));

    // the arena's own start is still in its start pause (started is set after it): not started twice
    [Fact]
    public void A_start_under_way_is_not_started_again() => Assert.Equal(WaveStep.None, ArenaWave.For(false, false, 0, 0));

    [Fact]
    public void An_arena_that_ended_here_is_left_alone() => Assert.Equal(WaveStep.None, ArenaWave.For(false, true, -1, 2));

    [Fact]
    public void No_host_wave_starts_nothing() => Assert.Equal(WaveStep.None, ArenaWave.For(false, false, -1, -1));

    // Dock_08's Wave 1 Dock Worker in Battle Dormant: its wave started here while this game followed (lead rejoins, 0.4)
    [Fact]
    public void A_child_still_waiting_in_a_wave_started_while_following_wakes() =>
        Assert.True(ArenaWave.WakesAgain(true, new[] { "BATTLE START", "WAKE" }));

    // out already (the runner's game woke it, its copy's state taken over): its state has no BATTLE START
    [Fact]
    public void A_child_out_already_is_left() => Assert.False(ArenaWave.WakesAgain(true, new[] { "FINISHED" }));

    // a wave this game started as the room's scene host: its own start reached its own enemies
    [Fact]
    public void A_wave_started_as_scene_host_is_left() =>
        Assert.False(ArenaWave.WakesAgain(false, new[] { "BATTLE START" }));

    [Fact]
    public void A_message_reads_back_its_path_and_wave() {
        Assert.Equal(("Battle Scene", 3), ArenaWave.Parse(ArenaWave.Message("Battle Scene", 3)));
        Assert.Equal(("Quest Scene/Final|Encounter", 0), ArenaWave.Parse(ArenaWave.Message("Quest Scene/Final|Encounter", 0)));
        Assert.Null(ArenaWave.Parse("Battle Scene"));
        Assert.Null(ArenaWave.Parse("Battle Scene|x"));
    }

    // (Ant_05b's lead rejoin) an original the runner's game killed, its hp set to 0 by SSMP, leaves its wave at the takeover
    [Fact]
    public void An_original_killed_in_the_runners_game_is_gone() {
        Assert.True(ArenaWave.Gone(0));
        Assert.True(ArenaWave.Gone(-3));
    }

    [Fact]
    public void A_living_enemy_or_a_child_with_no_health_stays() {
        Assert.False(ArenaWave.Gone(30));
        Assert.False(ArenaWave.Gone(null));
    }

    // Bay_Fort_04's hammocks: scenery with health 0 from the start is the wave's child, the living pirate hangs in it
    [Fact]
    public void A_hammock_with_a_living_pirate_in_it_stays() {
        Assert.True(ArenaWave.Holds(began: 0, inside: new[] { 85 }));
        Assert.False(ArenaWave.Holds(began: 0, inside: new[] { 0 }));
        Assert.False(ArenaWave.Holds(began: 0, inside: new int[0]));
    }

    // a killed enemy goes, whatever parts with health of their own it has
    [Fact]
    public void A_killed_enemy_holds_nobody() {
        Assert.False(ArenaWave.Holds(began: 50, inside: new[] { 85 }));
        Assert.False(ArenaWave.Holds(began: null, inside: new[] { 85 }));
    }

    [Fact]
    public void Only_a_game_that_followed_the_room_takes_its_arenas_over() {
        Assert.True(ArenaWave.TakesOver(followed: true, sceneHostNow: true));
        Assert.False(ArenaWave.TakesOver(followed: false, sceneHostNow: true));
        Assert.False(ArenaWave.TakesOver(followed: true, sceneHostNow: false));
    }

    // (0.5 enemies A) the Swamp Shaman's Shadow_18: a catalog room's arena is followed too, its waves only
    [Fact]
    public void A_catalog_rooms_arena_is_followed() {
        Assert.True(ArenaWave.Followed(catalog: true, followsCatalog: true));
        Assert.True(ArenaWave.Followed(catalog: false, followsCatalog: false));
        Assert.False(ArenaWave.Followed(catalog: true, followsCatalog: false));
    }

    // its start is the fight's (StartGate's hold), not the follow's
    [Fact]
    public void A_catalog_rooms_arena_takes_no_start_from_the_follow() {
        Assert.Equal(WaveStep.None, ArenaWave.InRoom(true, WaveStep.Start, late: false));
        Assert.Equal(WaveStep.Wave, ArenaWave.InRoom(true, WaveStep.Wave, late: false));
        Assert.Equal(WaveStep.Start, ArenaWave.InRoom(false, WaveStep.Start, late: false));
    }

    // (0.7.1 looks, NOTES 2856) the Summoned Saviour's and Bone_East_25's rejoin: back in a fight that is on
    [Fact]
    public void A_catalog_rooms_arena_starts_for_a_player_back_in_its_fight() {
        Assert.Equal(WaveStep.Start, ArenaWave.InRoom(true, WaveStep.Start, late: true));
        Assert.Equal(WaveStep.None, ArenaWave.InRoom(true, WaveStep.None, late: true));
        Assert.True(ArenaWave.StartsLate(inFight: true, won: false, hostOnS: ArenaWave.LateS));
    }

    // the Saviour's Battle Scene has a box at x -0.5, far outside his room (read 2026-12-19): his talk starts him, so
    // the game never uses it; his fight's own area (Start Range) says who is in. Bone_East_25's area is the whole room
    [Fact]
    public void An_arenas_box_counts_only_where_the_fights_area_is_the_whole_room() {
        Assert.True(ArenaWave.InsideArena(roomWide: false, hasBox: true, heroInBox: false));
        Assert.False(ArenaWave.InsideArena(roomWide: true, hasBox: true, heroInBox: false));
        Assert.True(ArenaWave.InsideArena(roomWide: true, hasBox: true, heroInBox: true));
        Assert.True(ArenaWave.InsideArena(roomWide: true, hasBox: false, heroInBox: false));
    }

    // outside the arena, or its own start still held: its gates would shut it out
    [Fact]
    public void A_player_not_in_the_fight_keeps_its_arena_open() =>
        Assert.False(ArenaWave.StartsLate(inFight: false, won: false, hostOnS: 60f));

    // the rejoined player walks in as the fight is won: nothing would open its gates again
    [Fact]
    public void A_won_fight_starts_no_arena() => Assert.False(ArenaWave.StartsLate(inFight: true, won: true, hostOnS: 60f));

    // both in: this game's arena starts by its own way in the same moment (the boss's copy, StartGate.FollowStart), and
    // BattleScene.StartBattle twice within its start pause starts its first wave twice
    [Fact]
    public void A_fight_only_just_on_is_left_to_its_own_start() =>
        Assert.False(ArenaWave.StartsLate(inFight: true, won: false, hostOnS: 0.5f));

    // (0.7.2) Bay_Ship_06: the friend's own first wave was done while it followed, the host died in it, and nothing ended
    // the wave after the takeover: no wave came and the gates stayed shut for the 115 s watched
    [Fact]
    public void An_arena_taken_over_counts_again() => Assert.True(ArenaWave.CountsNow(waveStarted: 10f, lastFrame: 40f));

    // the game's own StartWave counts a second after the wave's start: two counts would start the next wave twice
    [Fact]
    public void A_wave_whose_own_count_is_still_to_come_is_left_to_it() {
        Assert.False(ArenaWave.CountsNow(waveStarted: null, lastFrame: 40f));  // in its start delay
        Assert.False(ArenaWave.CountsNow(waveStarted: 39.5f, lastFrame: 40f));
        Assert.True(ArenaWave.CountsNow(waveStarted: 39f, lastFrame: 40f));
    }

    // (0.7.1 S25) the Summoned Saviour's room: Summon Burst waits for BATTLE START, the talk before it for CONVO_END
    [Fact]
    public void The_rooms_own_FSM_starts_with_the_scene_hosts_arena_once_it_waits_for_it() {
        Assert.True(ArenaWave.StartsRoom(0, ["BATTLE START"]));
        Assert.True(ArenaWave.StartsRoom(2, ["FINISHED", "BATTLE START"]));
        Assert.False(ArenaWave.StartsRoom(0, ["CONVO_END"]));
        Assert.False(ArenaWave.StartsRoom(-1, ["BATTLE START"]));
    }
}
