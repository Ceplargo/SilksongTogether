using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class StageEndsTests {
    private const float Grace = 0.3f;

    // (0.6 world A, 6d A; NOTES 1302) a boulder the host had reset to Dormant, woken at the take-over in its last state
    [Fact]
    public void A_boulder_woken_mid_drop_goes_back_by_its_reset() =>
        Assert.Equal("Reset", StageEnds.WakeState("Drop", "Dormant", resetLeadsToRest: true));

    [Fact]
    public void One_with_no_reset_goes_straight_to_its_rest() =>
        Assert.Equal("Dormant", StageEnds.WakeState("Shoot", "Dormant", resetLeadsToRest: false));

    [Fact]
    public void One_at_rest_is_left() => Assert.Null(StageEnds.WakeState("Dormant", "Dormant", resetLeadsToRest: true));

    [Fact]
    public void One_that_ended_here_stays_off_while_the_hosts_word_catches_up() {
        var endedAt = StageEnds.None;
        // a Flare Glitter's End switched it off here; the host's word, a delay old, still has it out
        Assert.True(StageEnds.LeavesOff(hostOut: true, wasOn: true, isOn: false, ref endedAt, 10f, Grace));
        Assert.Equal(10f, endedAt);
        Assert.True(StageEnds.LeavesOff(hostOut: true, wasOn: false, isOn: false, ref endedAt, 10.1f, Grace));
        // the host's word that it is off comes: nothing is waited on any more
        Assert.False(StageEnds.LeavesOff(hostOut: false, wasOn: false, isOn: false, ref endedAt, 10.15f, Grace));
        Assert.True(float.IsNaN(endedAt));
    }

    [Fact]
    public void One_the_host_still_has_out_after_the_grace_comes_back() {
        var endedAt = StageEnds.None;
        Assert.True(StageEnds.LeavesOff(hostOut: true, wasOn: true, isOn: false, ref endedAt, 10f, Grace));
        Assert.False(StageEnds.LeavesOff(hostOut: true, wasOn: false, isOn: false, ref endedAt, 10.31f, Grace));
    }

    [Fact]
    public void One_the_host_brings_out_is_switched_on() {
        // off here and the host's word turns to out: it was never on here, so nothing ended here
        var endedAt = StageEnds.None;
        Assert.False(StageEnds.LeavesOff(hostOut: true, wasOn: false, isOn: false, ref endedAt, 10f, Grace));
        Assert.True(float.IsNaN(endedAt));
    }

    [Fact]
    public void One_on_here_waits_on_nothing() {
        var endedAt = 9.9f;
        Assert.False(StageEnds.LeavesOff(hostOut: true, wasOn: true, isOn: true, ref endedAt, 10f, Grace));
        Assert.True(float.IsNaN(endedAt));
    }

    [Fact]
    public void The_grace_is_a_round_trip_an_interval_and_a_margin() {
        Assert.Equal(0.2f + 1f / 15f + 0.1f, StageEnds.Grace(0.2f, 1f / 15f), 5);
    }
}
