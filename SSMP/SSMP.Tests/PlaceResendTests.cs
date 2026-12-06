using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class PlaceResendTests {
    // the enemy just stopped: nothing yet
    [Fact]
    public void Nothing_goes_again_before_the_first_wait() {
        var sent = 0;
        Assert.False(PlaceResend.Due(50, ref sent));
        Assert.Equal(0, sent);
    }

    // dragoon_blast under lag: a lost last update left the Phantom 18 to 23 units up; it goes again at 0.1 and 0.3 s
    [Fact]
    public void The_place_goes_again_at_each_wait_once() {
        var sent = 0;
        Assert.True(PlaceResend.Due(120, ref sent));
        Assert.False(PlaceResend.Due(150, ref sent));
        Assert.True(PlaceResend.Due(310, ref sent));
        Assert.False(PlaceResend.Due(5000, ref sent));
        Assert.Equal(2, sent);
    }

    // a long frame past both waits: one send now, the second the frame after
    [Fact]
    public void A_long_frame_past_both_waits_sends_twice_in_turn() {
        var sent = 0;
        Assert.True(PlaceResend.Due(400, ref sent));
        Assert.True(PlaceResend.Due(410, ref sent));
        Assert.False(PlaceResend.Due(420, ref sent));
    }

    // an entity that never moved since it was made sends nothing: Entity starts its count at the end
    [Fact]
    public void Nothing_goes_before_a_first_move() {
        var sent = PlaceResend.AfterMs.Length;
        Assert.False(PlaceResend.Due(100000, ref sent));
    }
}
