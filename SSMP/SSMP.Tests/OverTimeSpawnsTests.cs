using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class OverTimeSpawnsTests {
    [Fact]
    public void Each_drop_is_sent() => Assert.True(OverTimeSpawns.Sends(atDrop: true));

    [Fact] // a dash that ends just short of a drop has none, and the copy must not guess one
    public void The_states_start_is_not() => Assert.False(OverTimeSpawns.Sends(atDrop: false));

    [Fact] // the copy trails her dash, and the tendril hurts where it comes out
    public void It_drops_where_the_hosts_was() => Assert.Equal((32.5f, 3.9f), OverTimeSpawns.Place((32.5f, 3.9f), (30.9f, 4.1f)));
}
