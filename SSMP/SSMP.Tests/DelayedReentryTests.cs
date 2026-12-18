using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B (NOTES 2113): the Widow's SlamString 4 entered twice 0.13 s apart; the copy's first entry's delayed strikes
// played on beside the second's, while the game's restart of the action's delay plays one set
public class DelayedReentryTests {
    private sealed class Handle;

    [Fact]
    public void A_second_wait_of_one_action_gives_back_the_first_to_stop() {
        var restarts = new DelayedOneShots.Restarts<Handle>();
        object strike = new(), other = new();
        Handle first = new(), second = new(), third = new();
        Assert.Null(restarts.Restart(strike, first));
        Assert.Same(first, restarts.Restart(strike, second));
        Assert.Null(restarts.Restart(other, third)); // another action's wait is its own
        Assert.Same(second, restarts.Restart(strike, new Handle()));
    }
}
