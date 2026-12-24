using Xunit;

namespace BossRule.Tests;

// (2026-11-20) an ordinary arena starts on every screen at once: Room_CrowCourt's arena started alone in a game
// that does not run the room, its gates shut there with no fight to win (probe_cc_lever, b-cc-before-hostff-p4.log)
public class ArenaStartTests {
    [Theory] // 0.7.1 hits, S31: the Heavy Sentry's arena starts by its Start Range's intro, not by the arena's own walk-in
    [InlineData("Start Range", "Idle", "ENTER", true)]
    [InlineData("Start Range", "Tension?", "FINISHED", false)]
    [InlineData("Start Range", "Roar Lock", "ENTER", false)] // the intro is on already
    [InlineData("Audio Boss Tension", "Idle", "ENTER", false)] // its music's own range plays as before
    public void A_start_ranges_walk_in_is_held(string name, string state, string fsmEvent, bool held) =>
        Assert.Equal(held, ArenaStart.IsRangeWalkIn(name, state, fsmEvent));

    [Theory]
    [InlineData(true, true, true)] // the late friend's walk-in after the win starts nothing
    [InlineData(true, false, false)] // before the win it starts the fight (held or not)
    [InlineData(false, true, false)] // the game alone is left as it is
    public void A_won_arenas_start_range_is_spent_in_a_session(bool inSession, bool completed, bool spent) =>
        Assert.Equal(spent, ArenaStart.RangeSpent(inSession, completed));

    [Fact]
    public void Another_games_start_starts_a_fresh_ordinary_arena_here() =>
        Assert.True(ArenaStart.Follows(sameRoom: true, catalogRoom: false, started: false, completed: false));

    [Fact]
    public void An_arena_already_started_or_won_here_is_left_alone() {
        Assert.False(ArenaStart.Follows(sameRoom: true, catalogRoom: false, started: true, completed: false));
        Assert.False(ArenaStart.Follows(sameRoom: true, catalogRoom: false, started: false, completed: true));
    }

    // (0.5 World B, 5b) Hang_04's Battle Scene sits in the additive scene Hang_04_boss: its start went to that "room",
    // where nobody was, and the friend who walked in alone was shut in with no fight to win
    [Fact]
    public void An_arena_in_a_rooms_additive_scene_is_in_that_room() {
        Assert.Equal("Hang_04", ArenaStart.RoomOf("Hang_04_boss", "Hang_04"));
        Assert.Equal("Hang_04", ArenaStart.RoomOf("Hang_04", "Hang_04"));
        Assert.Equal("Bone_01", ArenaStart.RoomOf("Bone_01", "Hang_04"));
        Assert.Equal("Hang_04b", ArenaStart.RoomOf("Hang_04b", "Hang_04"));
        Assert.Equal("Hang_04_boss", ArenaStart.RoomOf("Hang_04_boss", null));
    }

    [Theory]
    [InlineData("Room_CrowCourt_02", false)] // its Battle Start's intro starts the arena
    [InlineData("Bone_East_25", true)] // the guard's copy never wakes
    [InlineData("Memory_Ant_Queen", true)]
    public void A_follower_starts_the_bosss_arena_at_once_but_where_the_start_fsm_does(string scene, bool atOnce) =>
        Assert.Equal(atOnce, ArenaStart.FollowerStartsArena(scene));

    [Fact]
    public void A_boss_catalog_arena_or_another_room_does_not_follow() {
        Assert.False(ArenaStart.Follows(sameRoom: true, catalogRoom: true, started: false, completed: false));
        Assert.False(ArenaStart.Follows(sameRoom: false, catalogRoom: false, started: false, completed: false));
    }
}
