using System.Collections.Generic;
using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class GoodbyeTests {
    private static List<string> Leave(bool timedOut) {
        var did = new List<string>();
        Goodbye.Leave(timedOut, () => did.Add("goodbye"), () => did.Add("leaves"));
        return did;
    }

    [Fact]
    public void A_quit_says_goodbye_before_it_leaves() => Assert.Equal(["goodbye", "leaves"], Leave(timedOut: false));

    // in Steel Soul a goodbye right after a death is one for good
    [Fact]
    public void A_game_that_timed_out_leaves_without_one() => Assert.Equal(["leaves"], Leave(timedOut: true));
}
