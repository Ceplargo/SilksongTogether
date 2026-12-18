using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class GivenTimersTests {
    [Fact]
    public void An_atk_bells_end_timer_is_given_with_the_updates_age() {
        // (0.7 sounds B) In Air ends at End Timer 2: given a transit late, the copy landed once more
        Assert.Equal(1.95f + 0.06f, GivenTimers.Given("BoneBeast AtkBell L", "Control", "End Timer", 1.95f, 0.06f), 4);
    }

    [Fact]
    public void Every_other_float_is_given_as_sent() {
        Assert.Equal(1.95f, GivenTimers.Given("BoneBeast AtkBell L", "Control", "Ground Y", 1.95f, 0.06f));
        Assert.Equal(1.95f, GivenTimers.Given("BoneBeast DropBell M2", "Control", "End Timer", 1.95f, 0.06f));
        Assert.Equal(1.95f, GivenTimers.Given("BoneBeast AtkBell L", "Other", "End Timer", 1.95f, 0.06f));
        Assert.Equal(1.95f, GivenTimers.Given("BoneBeast AtkBell L", "Control", "End Timer", 1.95f, 0f));
    }

    // 0.7 sounds B (NOTES 2381): the hosting game's round trip is to its own server; the friend's leg came in the update
    [Fact]
    public void The_age_adds_the_scene_hosts_half_round_trip_to_this_games() {
        Assert.Equal(7, GivenTimers.SentLeg(14f)); // the hosting game: its own server on the PC
        Assert.Equal(36, GivenTimers.SentLeg(71f)); // the friend at lag 50
        Assert.Equal(255, GivenTimers.SentLeg(900f)); // clamped to a byte
        Assert.Equal(0, GivenTimers.SentLeg(float.NaN));
        Assert.Equal(0.007f + 0.036f, GivenTimers.Age(14f, 36), 4); // measure/sb-bellprint's update: 0.043, not 0.007
        Assert.Equal(0.036f, GivenTimers.Age(72f, 0), 4);
    }
}
