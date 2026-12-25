using System;
using Xunit;

namespace BossRule.Tests;

public class KnownPlayerTests {
    [Fact]
    public void No_player_calls_no_handler_and_the_next_one_still_runs() {
        var next = false;
        Action<string>? gone = null;
        gone += KnownPlayer.Only<string>(player => _ = player.Length);
        gone += _ => next = true;
        gone(null!);
        Assert.True(next);
    }

    [Fact]
    public void A_player_reaches_the_handler() {
        string? seen = null;
        KnownPlayer.Only<string>(player => seen = player)("Client");
        Assert.Equal("Client", seen);
    }
}
