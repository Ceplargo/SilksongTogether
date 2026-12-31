using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.5 World B, UNDERSTORE: the grind platforms (Under_03b, Under_06, Under_14) each pick one of three sprites at random,
// with a random flip, as they drop, and drop on their own clock or on their room controller's (Under_06's by where its
// own hero stands); Under_06's junk chutes flow on that controller's START and STOP. The walk pass read their damage
// boxes missing in one game and extra in the other in 8 to 39 of 15 to 42 samples. A game that is not its room's scene
// host leaves those steps to the scene host's words.
public class StepFollowsTests {
    [Fact]
    public void The_grind_platforms_and_junk_chutes_are_followed_and_nothing_else() {
        Assert.NotEqual(-1, StepFollows.KindOf("Understore Grind Plat", "Control"));
        Assert.NotEqual(-1, StepFollows.KindOf("Understore Grind Plat (3)", "Control"));
        Assert.NotEqual(-1, StepFollows.KindOf("junk_chute_ manual (1)", "Control"));
        Assert.NotEqual(-1, StepFollows.KindOf("junk_chute_ manual L", "Control"));
        Assert.Equal(-1, StepFollows.KindOf("Grind Plat Control New", "Control"));
        Assert.Equal(-1, StepFollows.KindOf("Understore Grind Plat", "Shift Hero"));
        Assert.Equal(-1, StepFollows.KindOf("steam_vent", "Control"));
        Assert.NotEqual(-1, StepFollows.KindOf("Zap Worm Lightning A", "Control"));
        Assert.NotEqual(-1, StepFollows.KindOf("Zap Worm Lightning B", "Control"));
        Assert.Equal(-1, StepFollows.KindOf("Zap Worm Lightning A", "hornet_multi_wounder"));
    }

    [Fact]
    public void A_following_game_leaves_only_the_steps_own_events_to_the_scene_host() {
        var plat = StepFollows.KindOf("Understore Grind Plat (1)", "Control");
        var chute = StepFollows.KindOf("junk_chute_ manual", "Control");
        Assert.True(StepFollows.Blocks(plat, "DROP"));
        Assert.True(StepFollows.Blocks(plat, "DROP SELF"));
        Assert.False(StepFollows.Blocks(plat, "FINISHED"));
        Assert.False(StepFollows.Blocks(plat, "LAND"));
        Assert.True(StepFollows.Blocks(chute, "START"));
        Assert.True(StepFollows.Blocks(chute, "STOP"));
        Assert.False(StepFollows.Blocks(chute, "DROP"));
        Assert.False(StepFollows.Blocks(-1, "DROP"));
    }

    [Fact]
    public void A_platform_is_told_once_its_sprite_is_picked_and_taken_from_its_pick_a_chute_as_told() {
        var plat = StepFollows.KindOf("Understore Grind Plat", "Control");
        var chute = StepFollows.KindOf("junk_chute_ manual", "Control");
        Assert.True(StepFollows.Tells(plat, "Antic Grind"));
        Assert.False(StepFollows.Tells(plat, "Choose Sprite"));  // a one-frame state: a look each frame can miss it
        Assert.False(StepFollows.Tells(plat, "Drop"));
        Assert.Equal("Choose Sprite", StepFollows.EnterOf(plat, "Antic Grind"));
        Assert.True(StepFollows.Tells(chute, "Flow"));
        Assert.True(StepFollows.Tells(chute, "Pause"));
        Assert.Equal("Flow", StepFollows.EnterOf(chute, "Flow"));
        Assert.True(StepFollows.Picks(plat));
        Assert.False(StepFollows.Picks(chute));
    }

    [Fact]
    public void A_word_carries_the_path_the_state_the_pick_and_the_flip() {
        var word = StepFollows.Word("Grind Plat Control New/Understore Grind Plat (2)", "Antic Grind", "Sprite 3", 1);
        Assert.True(StepFollows.TryParse(word, out var path, out var state, out var pick, out var flip));
        Assert.Equal("Grind Plat Control New/Understore Grind Plat (2)", path);
        Assert.Equal("Antic Grind", state);
        Assert.Equal("Sprite 3", pick);
        Assert.Equal(1, flip);
        Assert.True(StepFollows.TryParse(StepFollows.Word("junk_chute_ manual", "Flow", "", 0), out _, out state, out pick, out _));
        Assert.Equal("Flow", state);
        Assert.Equal("", pick);
        Assert.False(StepFollows.TryParse("no bars", out _, out _, out _, out _));
        Assert.False(StepFollows.TryParse("a|b|c|not a number", out _, out _, out _, out _));
    }

    [Fact]
    public void A_platform_left_waiting_by_a_following_game_starts_again_once_this_game_runs_the_room() {
        // a following game's DROP SELF was left to the scene host's words; the WaitBool that sends it fires once
        var plat = StepFollows.KindOf("Understore Grind Plat", "Control");
        Assert.False(StepFollows.Restarts(plat, sceneHost: false, state: "Drop Pause", secondsIn: 10f));
        Assert.False(StepFollows.Restarts(plat, sceneHost: true, state: "Drop Pause", secondsIn: 2f));
        Assert.True(StepFollows.Restarts(plat, sceneHost: true, state: "Drop Pause", secondsIn: 3.5f));
        Assert.False(StepFollows.Restarts(plat, sceneHost: true, state: "Antic Grind", secondsIn: 10f));
        Assert.False(StepFollows.Restarts(-1, sceneHost: true, state: "Drop Pause", secondsIn: 10f));
    }

    // 0.5 World B, 5b: Arborium_07's Zap Worm Lightning (A and B) strike on each game's own clock: Idle waits for that
    // game's own hero in its Attack Range (ENTER) or its parent's ATTACK, then Antic, Explode (a multi-hit wounder) and
    // Zap Pause (WaitRandom 0.75 to 1.25 s) back to Antic. The walk read the friend's strikes 0.27 s ahead of the host's.
    [Fact]
    public void A_following_game_leaves_the_lightnings_starts_to_the_scene_host_and_keeps_its_strike() {
        var zap = StepFollows.KindOf("Zap Worm Lightning A", "Control");
        Assert.True(StepFollows.Blocks(zap, "ENTER", "Idle"));
        Assert.True(StepFollows.Blocks(zap, "ATTACK", "Idle"));
        Assert.True(StepFollows.Blocks(zap, "FINISHED", "Zap Pause"));
        Assert.True(StepFollows.Blocks(zap, "FINISHED", "Start Pause"));
        Assert.False(StepFollows.Blocks(zap, "FINISHED", "Antic"));    // a told strike runs to its end
        Assert.False(StepFollows.Blocks(zap, "FINISHED", "Explode"));
        Assert.False(StepFollows.Blocks(zap, "EXIT", "Zap Pause"));    // its own hero out of range: back to Idle
        Assert.False(StepFollows.Blocks(zap, "FINISHED", "Init"));
        Assert.True(StepFollows.Tells(zap, "Antic"));
        Assert.False(StepFollows.Tells(zap, "Explode"));
        Assert.Equal("Antic", StepFollows.EnterOf(zap, "Antic"));
        Assert.False(StepFollows.Picks(zap));
        // the grind platforms still leave their DROP in any state
        Assert.True(StepFollows.Blocks(StepFollows.KindOf("Understore Grind Plat", "Control"), "DROP", "Drop Pause"));
    }

    [Fact]
    public void A_following_games_hero_in_range_wakes_the_scene_hosts_lightning_from_idle_only() {
        var zap = StepFollows.KindOf("Zap Worm Lightning B", "Control");
        Assert.True(StepFollows.Wakes(zap, "Idle", "ENTER"));
        Assert.True(StepFollows.Wakes(zap, "Idle", "ATTACK"));
        Assert.False(StepFollows.Wakes(zap, "Zap Pause", "FINISHED"));
        Assert.False(StepFollows.Wakes(zap, "Idle", "EXIT"));
        Assert.Equal("ATTACK", StepFollows.WakeEventOf(zap, "Idle"));
        Assert.Equal("", StepFollows.WakeEventOf(zap, "Antic"));       // one already striking keeps its own time
        Assert.False(StepFollows.Wakes(StepFollows.KindOf("Understore Grind Plat", "Control"), "Idle", "DROP"));
        Assert.Equal("", StepFollows.WakeEventOf(-1, "Idle"));
        // a lightning the scene host left in Zap Pause (it followed before: its FINISHED went) strikes again
        Assert.True(StepFollows.Restarts(zap, sceneHost: true, state: "Zap Pause", secondsIn: 3.5f));
        Assert.False(StepFollows.Restarts(zap, sceneHost: true, state: "Zap Pause", secondsIn: 1.3f));
        Assert.False(StepFollows.Restarts(zap, sceneHost: true, state: "Idle", secondsIn: 10f));
    }

    // 0.5.1 Enemies B, Task 8: the Coral King's roar (Memory_Coral_Tower) sends SPIKE UP to Boss Scene/Roar Spikes,
    // whose Do Spikes picks one of its four Spike Holders at random (GetRandomChild) and sends it SPIKE UP; the holder's
    // Control goes State 1 -> State 2 (SPIKE UP to its spikes) -> State 1 in that frame. Each game picked its own: the
    // final build's boss sweep saw Holder 1 on one screen and Holder 3 on the other.
    [Fact]
    public void The_roar_spikes_holders_follow_the_scene_hosts_pick_told_on_the_event_that_raises_them() {
        var holder = StepFollows.KindOf("Spike Holder 3", "Control");
        Assert.NotEqual(-1, holder);
        Assert.Equal(-1, StepFollows.KindOf("Roar Spikes", "Control"));  // the picker runs; its pick is left
        Assert.Equal(-1, StepFollows.KindOf("Coral Spike (1)", "Control"));
        Assert.True(StepFollows.Blocks(holder, "SPIKE UP", "State 1"));
        Assert.False(StepFollows.Blocks(holder, "SPIKE UP", "State 2"));
        Assert.False(StepFollows.Blocks(holder, "FINISHED", "State 2"));
        // State 2 lasts no frame: a look each frame never sees it, so it is told on the event that enters it
        Assert.True(StepFollows.TellsOnEvent(holder, "State 2"));
        Assert.False(StepFollows.TellsOnEvent(holder, "State 1"));
        Assert.Equal("State 2", StepFollows.EnterOf(holder, "State 2"));
        Assert.False(StepFollows.Picks(holder));
        // the kinds told from a look keep that way
        Assert.False(StepFollows.TellsOnEvent(StepFollows.KindOf("Understore Grind Plat", "Control"), "Antic Grind"));
        Assert.False(StepFollows.TellsOnEvent(StepFollows.KindOf("junk_chute_ manual", "Control"), "Flow"));
        Assert.False(StepFollows.TellsOnEvent(-1, "State 2"));
    }

    // 0.6 World B, 6a B: the Bell Eater's death (Bellway_Centipede_Arena). Centipede Control runs in each game; its Can Die
    // waits for CENTIPEDE DYING from the head's and butt's own Death Control, which a following game's copies never run, so
    // its fight stayed at Can Die: the arena's BodyWall Hero Blockers shut and no Bell Beast DefeatedCentipede NPC
    // (probe_6ab_after_win, local/runs/unit/2026-12-04-world-b-after-win-3.txt). The scene host's Death Head Antic (a
    // 1.5 s Wait, seen by a look) is told; a following game takes it and runs the rest itself.
    [Fact]
    public void The_bell_eaters_death_follows_the_scene_hosts_from_its_death_head() {
        var control = StepFollows.KindOf("Centipede Control", "Control");
        Assert.NotEqual(-1, control);
        Assert.Equal(-1, StepFollows.KindOf("Giant Centipede Head", "Control"));  // the bodies are SSMP's
        Assert.True(StepFollows.Tells(control, "Death Head Antic"));
        Assert.False(StepFollows.Tells(control, "Can Die"));
        Assert.False(StepFollows.Tells(control, "Wait For Both Left"));
        Assert.Equal("Death Head Antic", StepFollows.EnterOf(control, "Death Head Antic"));
        Assert.False(StepFollows.TellsOnEvent(control, "Death Head Antic"));
        // its fight before the death runs in each game as it did: no event is left to the scene host
        Assert.False(StepFollows.Blocks(control, "CENTIPEDE DYING", "Can Die"));
        Assert.False(StepFollows.Blocks(control, "NEXT", "Set P3"));
        Assert.False(StepFollows.Picks(control));
        Assert.False(StepFollows.Restarts(control, sceneHost: true, state: "Can Die", secondsIn: 10f));
    }

    // 0.7.4, NOTES 4407: Under_06's chutes stood for good once the player whose game ran the room walked out
    [Theory]
    [InlineData("junk_chute_ manual", "START", true)]
    [InlineData("junk_chute_ manual (3)", "STOP", true)]
    [InlineData("junk_chute_ manual L", "STOP", true)]  // it flows on its own clock's 1 s
    [InlineData("junk_chute_ manual L", "START", false)]  // its controller's, sent again with the next pattern
    [InlineData("junk_chute_ manual R", "START", false)]
    [InlineData("Understore Grind Plat", "DROP SELF", false)]  // Restarts
    [InlineData("Zap Worm Lightning A", "ENTER", false)]
    [InlineData("Spike Holder 1", "SPIKE UP", false)]  // the next roar picks again
    public void A_chutes_step_left_to_a_player_who_went_is_given_at_the_takeover(string name, string step, bool given) =>
        Assert.Equal(given, StepFollows.GivesLeft(name, step));

    // 0.7.1 looks, NOTES 3212: the Coral King's Uppercut Spear stands 8.21 units beside "the hero", each game's own, so
    // it rose in another place on each screen. Its own SPEAR still raises it in every game (a lost word leaves it where
    // the game put it); the scene host's x, told as it comes into Attack (a 2 s Wait), only moves it before it rises.
    [Fact]
    public void The_uppercut_spear_stands_where_the_scene_hosts_does() {
        var spear = StepFollows.KindOf("Uppercut Spear", "Control");
        Assert.NotEqual(-1, spear);
        Assert.Equal(-1, StepFollows.KindOf("Air Spear", "Control"));  // it stands at the king
        Assert.False(StepFollows.Blocks(spear, "SPEAR", "Idle"));
        Assert.True(StepFollows.Tells(spear, "Attack"));
        Assert.False(StepFollows.TellsOnEvent(spear, "Attack"));
        Assert.True(StepFollows.TryParse(StepFollows.Word("Boss Scene/Uppercut Spear", "Attack",
            StepFollows.PlaceWord(57.71f), 0), out _, out _, out var pick, out _));
        Assert.Equal(57.71f, StepFollows.PlaceOf(spear, pick));
        Assert.Null(StepFollows.PlaceOf(spear, ""));
        Assert.Null(StepFollows.PlaceOf(spear, "NaN"));
        Assert.Null(StepFollows.PlaceOf(StepFollows.KindOf("junk_chute_ manual", "Control"), "57.71"));
    }

    [Theory]
    [InlineData("Attack", 0f, "Now")]
    [InlineData("Attack", 0.3f, "Now")]
    [InlineData("Attack", 0.7f, "Never")]  // rising: it never moves
    [InlineData("Attack", 1.9f, "Never")]
    [InlineData("Idle", 5f, "AsItComes")]  // the word came first
    public void A_told_place_moves_the_spear_only_before_it_rises(string state, float secondsIn, string takes) =>
        Assert.Equal(takes, StepFollows.PlacingOf(StepFollows.KindOf("Uppercut Spear", "Control"), state, secondsIn).ToString());

    [Fact]
    public void A_word_kept_for_a_spear_that_never_came_is_not_the_next_ones() {
        Assert.True(StepFollows.StillKept(0.1f));
        Assert.False(StepFollows.StillKept(1.5f));  // two spears are 2 s apart at least
    }
}
