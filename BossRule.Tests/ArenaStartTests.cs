using Xunit;

namespace BossRule.Tests;

// (2026-11-20) an ordinary arena starts on every screen at once: Room_CrowCourt's arena started alone in a game
// that does not run the room, its gates shut there with no fight to win (probe_cc_lever, b-cc-before-hostff-p4.log)
public class ArenaStartTests {
    [Theory] // 0.7.1 hits, S31: the Heavy Sentry's arena starts by its Start Range's intro, not by the arena's own walk-in
    [InlineData("Start Range", "Idle", "ENTER", true)]
    [InlineData("Start Control", "Idle", "ENTER", true)] // 0.7.3: the pirates' mess hall (Bay_Ship_06)
    [InlineData("Start Range", "Tension?", "FINISHED", false)]
    [InlineData("Start Range", "Roar Lock", "ENTER", false)] // the intro is on already
    [InlineData("Audio Boss Tension", "Idle", "ENTER", false)] // its music's own range plays as before
    public void A_start_ranges_walk_in_is_held(string name, string state, string fsmEvent, bool held) =>
        Assert.Equal(held, ArenaStart.IsRangeWalkIn(name, state, fsmEvent));

    [Theory] // 0.7.4: the friend who walked into Song_04's won arena was shut in again, its first wave made anew
    [InlineData("Start Range", "Idle", "ENTER", true)]
    [InlineData("Start Control", "Idle", "ENTER", true)]
    [InlineData("Wake Scene", "Idle", "ENTER", true)] // 0.7.4: Song_04 and Cog_10_Destroyed
    [InlineData("Wake Scene", "Idle", "BATTLE COMPLETED", false)]
    [InlineData("Wake Scene", "Roar Lock", "ENTER", false)]
    [InlineData("Detector", "Idle", "ENTER", false)]
    public void A_starters_walk_in_is_known_for_the_spending_after_the_win(string name, string state, string fsmEvent, bool known) {
        Assert.Equal(known, ArenaStart.IsStarterWalkIn(name, state, fsmEvent));
    }

    [Fact]
    public void A_wake_scenes_walk_in_is_not_held() {
        Assert.False(ArenaStart.IsRangeWalkIn("Wake Scene", "Idle", "ENTER"));
    }

    [Theory] // 0.7.3, Bay_Ship_06: its fight begun or won here as another game's copy, the hall's own starter still waited
    [InlineData("Start Control", "Idle", true)]
    [InlineData("Start Control", "Start Battle", false)] // it started this fight itself
    [InlineData("Start Range", "Idle", false)] // Hang_04's walk-in has its own rule (RangeSpent)
    public void A_starter_still_waiting_as_its_arena_starts_or_ends_is_put_away(string name, string state, bool put) =>
        Assert.Equal(put, ArenaStart.StarterLeft(name, state));

    [Theory] // 0.7.3, Bay_Fort_12: the fight another player's talk began left this game's Smeebug idle, its gates shut
    [InlineData("Bay Smeebug", "Dialogue", "Idle F", true)]
    [InlineData("Bay Smeebug", "Dialogue", "Tink Left Short", true)] // struck just then
    [InlineData("Bay Smeebug", "Dialogue", "Start Battle", false)] // this game's own talk began it
    [InlineData("Bay Smeebug", "Dialogue", "Dying Setup", false)] // came in during the fight
    [InlineData("Bay Smeebug", "Dialogue", "Final 1", false)] // this player talks to him now
    [InlineData("Bay Smeebug", "Other", "Idle F", false)]
    [InlineData("Bay Pirate Boss", "Dialogue", "Idle F", false)]
    public void A_speaker_whose_talk_began_the_fight_elsewhere_is_left_waiting(string name, string fsm, string state, bool left) =>
        Assert.Equal(left, ArenaStart.SpeakerLeft(name, fsm, state));

    [Theory] // 0.7.3, Bay_Fort_12: two players in his talk at once, the second's ends after the win
    [InlineData("Bay Smeebug", "Battle In  Progress", true, true)] // the game's own name has two spaces
    [InlineData("Bay Smeebug", "Dying Setup", true, true)]
    [InlineData("Bay Smeebug", "Battle In  Progress", false, false)] // the fight still runs
    [InlineData("Bay Smeebug", "Final Convo 1", true, false)] // still in the talk: when it ends
    [InlineData("Bay Smeebug", "Final NPC Ready", true, false)]
    [InlineData("Bay Pirate Boss", "Dying Setup", true, false)]
    public void A_speaker_still_waiting_for_a_won_fight_is_told_of_it(string name, string state, bool won, bool told) =>
        Assert.Equal(told, ArenaStart.SpeakerMissedWin(name, "Dialogue", state, won));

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
