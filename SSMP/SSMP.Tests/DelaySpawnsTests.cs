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
}
