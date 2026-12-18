using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class SwitchSkipTests {
    // the Phantom's race (112111): the host's blast still on at its second switch-on (0.998 s, its self-off at 1.01 s),
    // the copy's turned itself off 0.012 s before the replay: the copy stays off, as the host's is a moment later
    [Fact]
    public void A_switch_on_that_did_nothing_in_the_host_s_game_skips_a_copy_just_off_by_itself() {
        Assert.True(SwitchSkip.Skips(hostAlreadyOn: true, copyOn: false, sinceOwnOff: 0.012f));
    }

    // Song Knight's Terrain Detector: the copy's off for longer, or turned off by SSMP (no own off): on as today
    [Fact]
    public void A_copy_off_for_longer_or_by_ssmp_comes_on_as_today() {
        Assert.False(SwitchSkip.Skips(hostAlreadyOn: true, copyOn: false, sinceOwnOff: 0.5f));
        Assert.False(SwitchSkip.Skips(hostAlreadyOn: true, copyOn: false, sinceOwnOff: float.PositiveInfinity));
    }

    // the host's came on fresh, or the copy's is on: nothing skipped
    [Fact]
    public void Anything_else_is_not_skipped() {
        Assert.False(SwitchSkip.Skips(hostAlreadyOn: false, copyOn: false, sinceOwnOff: 0.012f));
        Assert.False(SwitchSkip.Skips(hostAlreadyOn: true, copyOn: true, sinceOwnOff: 0.012f));
    }

    // the copy's own off is kept per object: an off by SSMP clears it, an own off sets its time
    [Fact]
    public void An_off_by_ssmp_clears_the_own_off() {
        var at = SwitchSkip.OwnOffAt(float.NaN, bySsmp: false, now: 3f);
        Assert.Equal(0.1f, SwitchSkip.Since(at, 3.1f), 3);
        Assert.Equal(float.PositiveInfinity, SwitchSkip.Since(SwitchSkip.OwnOffAt(at, bySsmp: true, now: 3.2f), 3.3f));
        Assert.Equal(float.PositiveInfinity, SwitchSkip.Since(float.NaN, 3.3f));
    }
}
