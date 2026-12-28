using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class BlastSettleTests {
    // the Thrower's stomp blast switched on: his place and facing go with it
    [Fact]
    public void Switching_on_a_hurt_box_sends_the_facing() {
        Assert.Equal(BlastSettle.FacesRight, BlastSettle.Flag(true, true, 1f));
        Assert.Equal(BlastSettle.FacesLeft, BlastSettle.Flag(true, true, -1.5f));
    }

    // an effect with no hurt box, or a switch-off, sends no place
    [Fact]
    public void Anything_else_sends_no_place() {
        Assert.Equal(BlastSettle.NoPlace, BlastSettle.Flag(true, false, 1f));
        Assert.Equal(BlastSettle.NoPlace, BlastSettle.Flag(false, true, -1f));
    }

    // the friend reads back what the host wrote; any other byte has no place after it
    [Fact]
    public void The_flag_reads_back() {
        Assert.True(BlastSettle.HasPlace(BlastSettle.Flag(true, true, -1f)));
        Assert.Equal(-1f, BlastSettle.Sign(BlastSettle.Flag(true, true, -1f)));
        Assert.Equal(1f, BlastSettle.Sign(BlastSettle.Flag(true, true, 1f)));
        Assert.False(BlastSettle.HasPlace(BlastSettle.NoPlace));
        Assert.False(BlastSettle.HasPlace(7));
    }

    // the host's turn reached the friend's body before the activation: the switch-on sees the host's place and facing at
    // the activation, and the body ends at its own place, with the facing as updated
    [Fact]
    public void A_turn_that_came_first_stays() {
        var body = (x: 5f, facing: -1f);
        (float x, float facing) atSwitchOn = (0f, 0f);
        BlastSettle.PosedFor(body, (3f, 1f), p => body = p, () => atSwitchOn = body);
        Assert.Equal((3f, 1f), atSwitchOn);
        Assert.Equal((5f, -1f), body);
    }

    // the host's "came on fresh" bit rides in the flag byte beside the facing; each reads back alone
    [Fact]
    public void The_fresh_bit_reads_back_beside_the_facing() {
        var right = BlastSettle.WithFresh(BlastSettle.FacesRight, true);
        Assert.True(BlastSettle.Fresh(right));
        Assert.True(BlastSettle.HasPlace(right));
        Assert.Equal(1f, BlastSettle.Sign(right));
        var left = BlastSettle.WithFresh(BlastSettle.FacesLeft, true);
        Assert.True(BlastSettle.HasPlace(left));
        Assert.Equal(-1f, BlastSettle.Sign(left));
        var none = BlastSettle.WithFresh(BlastSettle.NoPlace, true);
        Assert.True(BlastSettle.Fresh(none));
        Assert.False(BlastSettle.HasPlace(none));
        Assert.False(BlastSettle.Fresh(BlastSettle.WithFresh(BlastSettle.FacesLeft, false)));
        Assert.Equal(BlastSettle.FacesLeft, BlastSettle.WithFresh(BlastSettle.FacesLeft, false));
    }

    // the kelp hulk's stomp: its three explosions turn left or right at random as they come on; the host's side goes with it
    [Fact]
    public void A_random_flip_reads_back_beside_the_other_bits() {
        var left = BlastSettle.WithRoll(BlastSettle.WithFresh(BlastSettle.FacesRight, true), true, -1.4f);
        Assert.Equal(-1f, BlastSettle.Roll(left));
        Assert.Equal(1f, BlastSettle.Sign(left));
        Assert.True(BlastSettle.HasPlace(left));
        Assert.True(BlastSettle.Fresh(left));
        Assert.Equal(1f, BlastSettle.Roll(BlastSettle.WithRoll(BlastSettle.NoPlace, true, 1f)));
        Assert.False(BlastSettle.HasPlace(BlastSettle.WithRoll(BlastSettle.NoPlace, true, -1f)));
        Assert.Equal(0f, BlastSettle.Roll(BlastSettle.WithRoll(BlastSettle.FacesLeft, false, -1f)));  // nothing turns it at random
    }

    // a small gull wakes: the host flips "Off Plane" to false and switches its box by it, off; the copy's own "Off Plane"
    // still says true, and the host's way wins. The other bits read back beside it
    [Fact]
    public void The_hosts_way_wins_over_the_copys_own_value() {
        Assert.False(BlastSettle.On(BlastSettle.WithValue(BlastSettle.NoPlace, false), true));
        Assert.True(BlastSettle.On(BlastSettle.WithValue(BlastSettle.NoPlace, true), false));
        var on = BlastSettle.WithValue(BlastSettle.WithRoll(BlastSettle.WithFresh(BlastSettle.FacesLeft, true), true, 1f), true);
        Assert.True(BlastSettle.On(on, false));
        Assert.Equal(-1f, BlastSettle.Sign(on));
        Assert.Equal(1f, BlastSettle.Roll(on));
        Assert.True(BlastSettle.Fresh(on));
        Assert.False(BlastSettle.HasPlace(BlastSettle.WithValue(BlastSettle.NoPlace, false)));
        Assert.False(BlastSettle.Fresh(BlastSettle.WithValue(BlastSettle.NoPlace, false)));
        Assert.Equal(0f, BlastSettle.Roll(BlastSettle.WithValue(BlastSettle.NoPlace, false)));
    }
}
