using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class StaleSwitchesTests {
    // the friend's game frozen 1.4 s from her Drop Antic: her Dragoon Blast's switch-on came about 1 s before it applied
    [Fact]
    public void A_blast_switch_on_that_waited_a_second_is_left_out() =>
        Assert.True(StaleSwitches.Skips(1.05, true, false, true, false));

    // a normal frame: the packet came within the frame before
    [Fact]
    public void One_that_waited_a_frame_plays() => Assert.False(StaleSwitches.Skips(0.02, true, false, true, false));

    [Fact]
    public void One_that_waited_exactly_the_limit_is_left_out() =>
        Assert.True(StaleSwitches.Skips(StaleSwitches.AfterS, true, false, true, false));

    // switched back on its state's exit: the copy's exit switches it off when the host's later state comes
    [Fact]
    public void One_reset_on_exit_plays() => Assert.False(StaleSwitches.Skips(1.05, true, true, true, false));

    // a switch-off, an object with no hurt box (an effect, a focus), or one already on: as before
    [Fact]
    public void A_switch_off_plays() => Assert.False(StaleSwitches.Skips(1.05, false, false, true, true));

    [Fact]
    public void One_without_a_hurt_box_plays() => Assert.False(StaleSwitches.Skips(1.05, true, false, false, false));

    [Fact]
    public void One_already_on_plays() => Assert.False(StaleSwitches.Skips(1.05, true, false, true, true));

    [Fact]
    public void Outside_a_packet_nothing_waited() => Assert.Equal(0, StaleSwitches.WaitedS);
}
