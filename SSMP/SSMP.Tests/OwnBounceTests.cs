using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B: the Bell Beast's AtkBells bounced 3 or 4 times a bounce in the other game (2026-12-07_125723-sweep): the
// follow put the copy back below the ground from an update older than the host's bounce
public class OwnBounceTests {
    [Fact]
    public void A_fall_its_own_fsm_turned_up_is_a_bounce() {
        Assert.True(OwnBounce.Turned(-12f, 14f));
        Assert.False(OwnBounce.Turned(-12f, -13f)); // still falling
        Assert.False(OwnBounce.Turned(5f, 14f)); // it was going up already: the host's own rise
    }

    [Fact]
    public void The_follow_waits_while_the_hosts_update_still_falls() {
        Assert.True(OwnBounce.Holds(10f, 10.05f, -11f));
        Assert.False(OwnBounce.Holds(10f, 10.05f, 13f)); // the host's bounce has come
        Assert.False(OwnBounce.Holds(10f, 10.3f, -11f)); // no rising update in MaxHold: it follows again
        Assert.False(OwnBounce.Holds(float.NegativeInfinity, 10f, -11f)); // never bounced here
    }
}
