using System.Collections.Generic;
using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class SilkSpikesTests {
    [Theory]
    [InlineData("TINK", true)]
    [InlineData("TINK HEAVY", true)]
    [InlineData("HERO SPIKED", true)]
    [InlineData("ATTACK CLEAR", false)]  // hers: every game's own copy of it
    [InlineData("FINISHED", false)]
    [InlineData(null, false)]
    public void A_players_own_touch_goes_to_the_scene_host(string? sent, bool goes) {
        Assert.Equal(goes, SilkSpikes.IsPlayers(sent));
    }

    [Theory]
    [InlineData("Spike Floor 1", true)]
    [InlineData("Spike Floor 6", true)]
    [InlineData("Spike Floor 0", false)]
    [InlineData("Spike Floor 7", false)]
    [InlineData("Spike Floor 12", false)]
    [InlineData("Spike Floors", false)]
    [InlineData("Silk Boss", false)]
    public void Only_the_floors_do(string name, bool floor) {
        Assert.Equal(floor, SilkSpikes.IsFloor(name));
    }

    [Theory]
    [InlineData("Yank", true)]
    [InlineData("Slam", true)]
    [InlineData("Spikes Out", true)]
    [InlineData("Tink", true)]
    [InlineData("Idle", false)]
    [InlineData("Antic", false)]
    [InlineData("Spikes Away", false)]
    [InlineData("Spikes End", false)]
    [InlineData(null, false)]
    public void The_hosts_floor_takes_it_while_its_spikes_are_up(string? state, bool takes) {
        Assert.Equal(takes, SilkSpikes.Takes(state));
        Assert.Equal(takes, SilkSpikes.Counts(state, 100, 100, 1, new HashSet<int>()));
    }

    [Fact]
    public void The_message_holds_one_of_three_events() {
        foreach (var sent in new[] { "TINK", "TINK HEAVY", "HERO SPIKED" }) {
            Assert.Equal(sent, SilkSpikes.EventOf(SilkSpikes.NumberOf(sent)!.Value));
        }

        Assert.Null(SilkSpikes.EventOf(3));
        Assert.Null(SilkSpikes.EventOf(255));
        Assert.Null(SilkSpikes.NumberOf("ATTACK CLEAR"));
    }

    [Theory]
    [InlineData(100, 100, true)]  // struck on the first update of this rise
    [InlineData(140, 100, true)]
    [InlineData(99, 100, false)]  // struck on the rise before, come late
    [InlineData(100, 1100, false)]  // the same, over 64 updates before (UpdateOrder.Window)
    [InlineData(20, 65500, true)]  // the numbers go round
    [InlineData(65500, 20, false)]
    public void A_touch_of_an_earlier_rise_is_dropped(int seen, int rise, bool counts) {
        Assert.Equal(counts, SilkSpikes.Counts("Spikes Out", (ushort) seen, (ushort) rise, 1, new HashSet<int>()));
    }

    [Fact]
    public void A_floor_given_spikes_out_from_its_pull_goes_through_the_slam() {
        // its sound, shake and tilt: 2 of 11 slams were passed over in the friend's game (2026-12-27_061314-sweep-pair3)
        Assert.Equal("Slam", ThroughStates.Through("Spike Floor 3", "Control", "Yank", "Spikes Out"));
        Assert.Null(ThroughStates.Through("Spike Floor 3", "Control", "Tink", "Spikes Out"));
        Assert.False(ThroughStates.Again("Spike Floor 3", "Control", "Yank", "Spikes Out"));
    }

    [Fact]
    public void Each_touch_counts_once() {
        var counted = new HashSet<int>();
        Assert.True(SilkSpikes.Counts("Spikes Out", 100, 100, 7, counted));
        Assert.False(SilkSpikes.Counts("Tink", 100, 100, 7, counted));  // the same one again
        Assert.True(SilkSpikes.Counts("Tink", 100, 100, 8, counted));  // another player's, or the next
    }
}
