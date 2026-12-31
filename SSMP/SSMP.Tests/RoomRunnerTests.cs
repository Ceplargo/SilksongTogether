using SSMP.Game.Server;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.4, Steel Soul with friends) A player dead for good never runs a room.</summary>
public class RoomRunnerTests {
    [Fact]
    public void The_dead_run_no_room_they_come_into() {
        Assert.False(RoomRunner.Enters(true, false, []));
        Assert.False(RoomRunner.Enters(true, true, []));
        Assert.False(RoomRunner.Enters(true, false, [false]));
    }

    [Fact]
    public void A_living_player_runs_a_room_where_only_the_dead_are() {
        Assert.True(RoomRunner.Enters(false, false, [true, true]));
        Assert.False(RoomRunner.Enters(false, false, [true, false]));
    }

    [Fact]
    public void Without_the_dead_all_is_as_before() {
        Assert.True(RoomRunner.Enters(false, false, []));
        Assert.False(RoomRunner.Enters(false, false, [false]));
        Assert.True(RoomRunner.Enters(false, true, [false]));  // the one who ran it comes back
    }

    [Fact]
    public void The_room_goes_on_to_the_next_living_player_or_to_nobody() {
        Assert.Equal(1, RoomRunner.Next([true, false, false]));
        Assert.Equal(0, RoomRunner.Next([false, true]));
        Assert.Equal(-1, RoomRunner.Next([true, true]));
        Assert.Equal(-1, RoomRunner.Next([]));
    }
}
