using Xunit;

namespace BossRule.Tests;

public class CutsceneRunTests {
    // An ability shrine's Inspection FSM: Idle until the interaction, then Look Back onward (Mosstown_02)
    private static CutsceneRun Shrine() => new(new[] { "Look Back" });

    // (0.5.1 world B) Grand Mother Silk's Death Sequence: a bind (Bind 1) or the Needolin (Needolin Strum) chooses her ending
    private static CutsceneRun Ending() => new(new[] { "Needolin Strum", "Bind 1" }, oneChoice: true);

    // the friend bound as the host played the Needolin, in the same moment: the friend's game (not the scene host)
    // gives way, and both play the Needolin's ending
    [Fact]
    public void A_choice_made_in_the_same_moment_ends_as_the_scene_hosts() {
        var friend = Ending();
        friend.Entered("Bind 1", followed: false);
        Assert.True(friend.Follows(1, "Needolin Strum", "Bind 1", runsBoss: false));
        Assert.False(friend.Leads);
        Assert.True(friend.HoldsInput);
        var host = Ending();
        host.Entered("Needolin Strum", followed: false);
        Assert.False(host.Follows(1, "Bind 1", "Needolin Strum", runsBoss: true));
        Assert.True(host.Leads);
        Assert.False(host.HoldsInput);
    }

    // both chose the Needolin: the friend's game, already past its start, gives way but is not sent back
    [Fact]
    public void The_same_choice_in_the_same_moment_moves_nothing_back() {
        var friend = Ending();
        friend.Entered("Needolin Strum", followed: false);
        friend.Entered("Soul Snare Rising", followed: false);
        Assert.False(friend.Follows(1, "Needolin Strum", "Soul Snare Rising", runsBoss: false));
        Assert.False(friend.Leads);
        Assert.True(friend.HoldsInput);
        Assert.False(friend.Follows(2, "Soul Snare Rising", "Soul Snare Rising 2", runsBoss: false));
    }

    // the other game chose first: this one follows it, its own presses held; a run that is not one-choice never gives way
    [Fact]
    public void A_followed_choice_holds_its_followers_presses_and_other_runs_never_give_way() {
        var follower = Ending();
        Assert.False(follower.HoldsInput);
        Assert.True(follower.Follows(1, "Needolin Strum", "Bind Or Needolin"));
        follower.Entered("Needolin Strum", followed: true);
        Assert.True(follower.HoldsInput);
        var shrine = Shrine();
        shrine.Entered("Look Back", followed: false);
        Assert.False(shrine.Follows(1, "Look Back", "Weaver BG Up", runsBoss: false));
        Assert.True(shrine.Leads);
        Assert.False(shrine.HoldsInput);
    }

    [Fact]
    public void A_waiting_cutscene_follows_another_games_start() => Assert.True(Shrine().Follows(1, "Look Back", "Idle"));

    [Fact]
    public void A_waiting_cutscene_does_not_jump_into_the_middle() => Assert.False(Shrine().Follows(5, "Bind Ready", "Idle"));

    [Fact]
    public void Once_started_it_follows_each_later_state_it_has_not_entered() {
        var run = Shrine();
        run.Entered("Look Back", followed: true);
        Assert.True(run.Follows(3, "Weaver Dialogue", "Weaver BG Up"));
    }

    // both players set it off in the same moment: each game's start reaches the other, and neither starts again
    [Fact]
    public void A_second_start_does_nothing() {
        var run = Shrine();
        run.Entered("Look Back", followed: false);
        run.Entered("Weaver BG Up", followed: false);
        Assert.False(run.Follows(1, "Look Back", "Weaver BG Up"));
    }

    // its own FSM ran ahead of the other game's: a state it passed already never moves it back
    [Fact]
    public void A_state_it_entered_already_never_moves_it_back() {
        var run = Shrine();
        run.Entered("Look Back", followed: true);
        run.Entered("Weaver BG Up", followed: false);
        run.Entered("Weaver Dialogue", followed: false);
        Assert.False(run.Follows(2, "Weaver BG Up", "Weaver Dialogue"));
    }

    [Fact]
    public void Only_its_own_states_after_the_start_are_told() {
        var run = Shrine();
        Assert.False(run.Entered("Idle", followed: false));
        Assert.True(run.Entered("Look Back", followed: false));
        Assert.True(run.Entered("Weaver Dialogue", followed: false));
        Assert.False(run.Entered("Weaver Dialogue", followed: false));
        Assert.False(run.Follows(9, "Bind Ready", "Weaver Dialogue"));  // the leader follows nobody
    }

    // (0.5 enemies B) The First Sinner's intro (Slab_10b): in a game that does not run her she is SSMP's copy of the
    // scene host's First Weaver, so its own Shoot Down never saw her land and its hero stayed held there. The game that
    // runs her tells her landing (Intro Land) though it follows, and the leader and every other game follow it, past any
    // number the leader's run told (the told state's number is the teller's own)
    private static CutsceneRun Sinner() => new(new[] { "Look Back" }, null, new[] { "Intro Land" });

    [Fact]
    public void Her_landing_is_told_by_the_game_that_runs_her_and_followed_by_the_leader() {
        var runner = Sinner();
        Assert.False(runner.Entered("Look Back", followed: true, runsBoss: true));
        Assert.False(runner.Entered("Shoot Down", followed: true, runsBoss: true));
        Assert.True(runner.Entered("Intro Land", followed: false, runsBoss: true));
        Assert.False(runner.Entered("Set Respawn", followed: false, runsBoss: true));  // the rest is the leader's to tell

        var leader = Sinner();
        leader.Entered("Look Back", followed: false);
        leader.Entered("Shoot Down", followed: false);
        Assert.True(leader.Follows(0, "Intro Land", "Shoot Down"));
        Assert.False(leader.Follows(1, "Set Respawn", "Shoot Down"));  // the leader follows nothing else

        var other = Sinner();  // a third game, following the leader's numbers
        other.Entered("Look Back", followed: true);
        Assert.True(other.Follows(9, "Shoot Down", "Look Back"));
        other.Entered("Shoot Down", followed: true);
        Assert.True(other.Follows(0, "Intro Land", "Shoot Down"));
    }

    // (0.7.4, NOTES 4104) the game that ran her left while this one's player waited for her landing: this game runs her now,
    // where the other had her, so she breaks out and falls again here
    private static CutsceneRun Taken(bool started, params string[] entered) {
        var run = new CutsceneRun(new[] { "Look Back" }, null, new[] { "Intro Land" }, takenOver: new[] { "Break Out", "Shoot Down" });
        if (started) run.Entered("Look Back", followed: false);
        foreach (var state in entered) run.Entered(state, followed: false);
        return run;
    }

    [Theory]
    [InlineData("Break Out", "Break Out")]
    [InlineData("Shoot Down", "Break Out")]
    [InlineData("Dialogue", null)]  // still to come: this game plays them itself
    [InlineData("Set Respawn", null)]  // she landed
    public void A_game_that_takes_her_over_as_she_breaks_out_plays_it_again(string current, string? again) {
        var run = Taken(true, current);
        Assert.Null(run.TakesOver(false, current));
        Assert.Equal(again, run.TakesOver(true, current));
        Assert.Null(run.TakesOver(true, current));  // once a takeover
    }

    [Fact]
    public void A_game_that_ran_her_all_along_or_never_began_plays_nothing_again() {
        var ran = Taken(true);
        Assert.Null(ran.TakesOver(true, "Look Back"));
        Assert.Null(ran.TakesOver(true, "Shoot Down"));
        Assert.Null(Taken(false).TakesOver(true, "Shoot Down"));
        var plain = Sinner();
        plain.Entered("Look Back", followed: false);
        Assert.Null(plain.TakesOver(true, "Shoot Down"));  // an entry with no taken_over
    }

    [Fact]
    public void Her_landing_moves_no_game_that_reached_it_and_no_other_game_tells_it() {
        var leader = Sinner();
        leader.Entered("Look Back", followed: false);
        Assert.True(leader.Entered("Intro Land", followed: false, runsBoss: true));  // a leader that runs her, as before
        Assert.False(leader.Follows(0, "Intro Land", "Set Respawn"));
        var follower = Sinner();
        follower.Entered("Look Back", followed: true);
        Assert.False(follower.Entered("Intro Land", followed: false, runsBoss: false));
        Assert.False(Sinner().Follows(0, "Intro Land", "Idle"));  // never started: nothing to land in
    }

    // A game that started by a follow tells nothing: its own states (a dialogue it ran on while the leader's had ended)
    // would have sent the leader back to them
    [Fact]
    public void A_run_started_by_a_follow_tells_nothing_and_follows_on() {
        var run = Shrine();
        Assert.False(run.Entered("Look Back", followed: true));
        Assert.False(run.Entered("Weaver BG Up", followed: false));
        Assert.True(run.Follows(4, "Dialogue End", "Weaver BG Up"));
    }

    // the leader numbers each state it tells, so a follower knows which came first
    [Fact]
    public void The_leader_numbers_each_state_it_tells() {
        var run = Shrine();
        Assert.True(run.Entered("Look Back", followed: false));
        Assert.True(run.Entered("Weaver BG Up", followed: false));
        Assert.False(run.Entered("Weaver BG Up", followed: false));
        Assert.Equal(2, run.Sent);
    }

    // a crest's To Memory branches away (Load Memory Scene false cancels it) only in its FSM's own update: set by a
    // follow, it ran on into its room change to a memory this game lacks (Memory_Beast) and the hero hung between rooms
    [Fact]
    public void A_state_its_row_skips_is_never_followed() {
        var run = new CutsceneRun(new[] { "Jump Up" }, new[] { "To Memory" });
        run.Entered("Jump Up", followed: true);
        Assert.False(run.Follows(9, "To Memory", "Cancel Rumble"));
        Assert.True(run.Follows(10, "Take Control", "Cancel Rumble"));
    }

    // Grand Mother Silk's challenge pressed by the other player: her fight's gate started this game's intro too, with no
    // press to take its hero (NOTES 921). Not once this game's is past its start, nor in a run that follows
    [Fact]
    public void A_scene_its_fight_started_here_is_told_from_one_a_press_started() {
        var run = new CutsceneRun(new[] { "Challenge Cam" });
        Assert.False(run.StartedByFight("Challenge Cam", "Idle"));
        run.Entered("Challenge Cam", followed: false);
        Assert.True(run.StartedByFight("Challenge Cam", "Challenge Cam"));
        Assert.False(run.StartedByFight("Burst Anim", "Burst Anim"));
        Assert.False(run.StartedByFight("Challenge Cam", "Silk Enter"));
        var follower = new CutsceneRun(new[] { "Challenge Cam" });
        follower.Entered("Challenge Cam", followed: true);
        Assert.False(follower.StartedByFight("Challenge Cam", "Challenge Cam"));
        // the game that runs her gives its hero back itself then (it came back 6 s late, by the safety timeout)
        Assert.False(run.GivesBack(runsBoss: true));
        run.HeroTaken = true;
        Assert.True(run.GivesBack(runsBoss: true));
        Assert.True(follower.GivesBack(runsBoss: true));
    }

    // (0.7.4, NOTES 4430) the Pirate Captain's shrine: the game that ran him left the room with its own message closed
    [Fact]
    public void A_scene_begun_anew_by_a_takeover_goes_back_to_the_message_still_to_be_closed() {
        var run = new CutsceneRun(new[] { "Jump Up" }, new[] { "To Memory", "Reload Scene" });
        Assert.False(run.BackToMessage("Idle"));  // not started
        run.Entered("Jump Up", followed: true);
        run.Entered("Bind", followed: true);
        Assert.False(run.BackToMessage("Idle"));  // cut off before its message
        run.Entered(CutsceneRun.Message, followed: false);
        Assert.False(run.BackToMessage(CutsceneRun.Message));  // still in it: no takeover
        Assert.False(run.BackToMessage("Init"));  // the boss's own machine is not up yet
        Assert.True(run.BackToMessage("Idle"));
        run.Entered(CutsceneRun.MessageClosed, followed: false);
        Assert.False(run.BackToMessage("Idle"));  // closed: this player is on their way
    }

    // a lost state's resend can come in after a newer one: it never moves the follower back (the shrine's End after its
    // Set Finished would have run the end twice)
    // (0.7.3, NOTES 3767) the start's packet lost and sent again comes in after the states told since
    [Fact]
    public void A_start_that_comes_in_late_is_followed_all_the_same() {
        var run = Shrine();
        Assert.False(run.Follows(2, "Weaver BG Up", "Idle"));
        Assert.True(run.Follows(1, "Look Back", "Idle"));
        run.Entered("Look Back", followed: true);
        Assert.True(run.Follows(3, "Weaver Dialogue", "Look Back"));
    }

    [Fact]
    public void A_state_told_before_one_already_seen_moves_nothing() {
        var run = Shrine();
        Assert.True(run.Follows(1, "Look Back", "Idle"));
        run.Entered("Look Back", followed: true);
        Assert.True(run.Follows(12, "Set Finished", "Get Up"));
        run.Entered("Set Finished", followed: true);
        Assert.False(run.Follows(11, "End", "Set Finished"));
    }
}
