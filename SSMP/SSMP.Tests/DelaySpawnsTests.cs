using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class DelaySpawnsTests {
    // the Widow's Slams Outer: her last slash 0.161 s in, the state left in that frame; the copy's exit comes as its wait
    // is about to end
    [Fact]
    public void A_spawn_due_as_the_state_is_left_is_made() => Assert.True(DelaySpawns.AtExit(false, 0.155f, 0.161f));

    [Fact]
    public void A_spawn_the_host_left_before_is_not() => Assert.False(DelaySpawns.AtExit(false, 0.05f, 0.24f));

    [Fact]
    public void A_spawn_made_already_is_not_made_again() => Assert.False(DelaySpawns.AtExit(true, 0.3f, 0.1f));

    // (0.6) the friend's game time stood still about 0.12 s while its frames ran: at the host's Slams Outer exit its
    // game-time elapsed was under 0.012 s, the real one about 0.13 s, and her 8th slash (host delay 0.10 to 0.111 s)
    // was due; game time plus the 0.1 s allowance (0.105 s) fell short of 0.111 s (known-differences, 0.5.1's gate)
    [Fact]
    public void A_frozen_game_time_still_makes_the_due_slash() =>
        Assert.True(DelaySpawns.AtExit(false, DelaySpawns.Elapsed(0.005f, 0.13f), 0.111f));

    // a spawn whose delay the host's state never reached is still not made, the real clock read
    [Fact]
    public void The_real_clock_adds_no_spawn_the_host_left_before() =>
        Assert.False(DelaySpawns.AtExit(false, DelaySpawns.Elapsed(0.05f, 0.06f), 0.24f));

    // (0.7) a late replay: the friend got Slams Outer's 8 spawns 0.277 s after the host entered it, the host's exit to
    // Scream End (its FINISHED: all 8 made) about 0.05 s later, and 5 of 8 never came (test PC round 5, lag 50). A state
    // left by FINISHED made every spawn in the host's game, so the copy's waits run on past the exit.
    [Fact]
    public void A_state_left_by_finished_runs_out_its_waits() =>
        Assert.True(DelaySpawns.RunsOutPastExit(["FINISHED"]));

    // left by another event (a hit, a stagger), the host's later spawns were cut: the exit decides, as before
    [Fact]
    public void A_state_left_by_another_event_does_not() =>
        Assert.False(DelaySpawns.RunsOutPastExit(["TOOK DAMAGE"]));

    // the next state reached by FINISHED and by another event too: which one left it is unknown, so as before
    [Fact]
    public void A_state_with_another_way_to_the_next_does_not() =>
        Assert.False(DelaySpawns.RunsOutPastExit(["FINISHED", "STUN"]));

    // no transition of the state leads to the next (a state set from outside, as a forced one): as before
    [Fact]
    public void A_state_with_no_way_to_the_next_does_not() => Assert.False(DelaySpawns.RunsOutPastExit([]));

    // (0.7 hits) the copy learnt Evade 1 straight after Slams Outer (Scream End and Set Evade To Idle never sent): Slams
    // Outer is left by FINISHED alone and Evade 1 is reached by its own transitions, so the host made every spawn
    [Fact]
    public void A_skip_from_a_state_left_only_by_finished_runs_out() =>
        Assert.True(DelaySpawns.RunsOutPastSkip(["FINISHED"], true));

    // SlamString 4 (FINISHED or TOOK DAMAGE): a skip may have come through the hit, which cut the host's waits too
    [Fact]
    public void A_skip_from_a_state_with_another_way_out_does_not() =>
        Assert.False(DelaySpawns.RunsOutPastSkip(["FINISHED", "TOOK DAMAGE"], true));

    // Stun Start, a global transition's target, or a state the own transitions never reach: as before
    [Fact]
    public void A_skip_to_a_state_not_reached_by_own_transitions_does_not() =>
        Assert.False(DelaySpawns.RunsOutPastSkip(["FINISHED"], false));

    // Ptn All has no transitions of its own (the sweep forces it in and out): as before
    [Fact]
    public void A_skip_from_a_state_with_no_own_transitions_does_not() =>
        Assert.False(DelaySpawns.RunsOutPastSkip([], true));

    // a dying dancer's Stun Effect is never made in the host's game; the Widow's slashes keep their replay
    [Fact]
    public void Only_the_cogwork_dancers_delayed_spawns_are_sent_as_they_are_made() {
        Assert.True(DelaySpawns.SentWhenMade("Cog_Dancers_boss"));
        Assert.False(DelaySpawns.SentWhenMade("Belltown_Shrine"));
        Assert.False(DelaySpawns.SentWhenMade(null));
    }
}
