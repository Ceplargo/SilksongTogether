using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B (NOTES 2725): the Fourth Chorus stunned in Swipe R before its swipe sound in the lead's game; the copy
// played it from its own wait 27 ms before the stun's leave came (friend first, lag 50, 2026-12-11_182114-sweep)
public class DelayedCutTests {
    private const float Send = 0.017f, Frame = 0.0167f; // SSMP's high send rate, 17 ms; a 60 fps frame

    [Fact]
    public void A_sound_played_within_one_lag_before_the_leave_is_cut() {
        Assert.True(DelayedOneShots.CutAtExit(999.879f, 999.906f, 0.1f, Send, Frame));
        Assert.True(DelayedOneShots.CutAtExit(10f, 10.04f, 0.1f, Send, Frame));
    }

    [Fact]
    public void At_no_lag_a_leave_one_send_and_a_frame_after_the_sound_is_cut() {
        // 0.7 sounds A (the project's ruling on Sounds B's trace): the Widow's SlamString 4 left in the host's game
        // just before its spinner_silk_multi_strike; its leave reached the friend one send interval after the copy
        // played it, at no lag (in place after plan2's Widow block: 2026-12-12_142554, 140851, 143829)
        Assert.True(DelayedOneShots.CutAtExit(10f, 10.017f, 0.002f, Send, Frame));
        Assert.True(DelayedOneShots.CutAtExit(10f, 10.03f, 0.002f, Send, Frame));
        Assert.True(DelayedOneShots.CutAtExit(10f, 10.03f, 0f, Send, Frame)); // a round trip under half a millisecond
    }

    [Fact]
    public void Not_one_the_lead_played_too_one_not_played_or_with_no_round_trip() {
        // its leave came over a lag, a send and a frame after: played there too
        Assert.False(DelayedOneShots.CutAtExit(999.879f, 999.99f, 0.1f, Send, Frame));
        Assert.False(DelayedOneShots.CutAtExit(10f, 10.04f, 0.002f, Send, Frame)); // at no lag
        Assert.False(DelayedOneShots.CutAtExit(-1f, 999.906f, 0.1f, Send, Frame)); // not played: its wait is stopped instead
        Assert.False(DelayedOneShots.CutAtExit(999.879f, 999.906f, 0f, 0f, Frame)); // no client: no round trip, no sends
    }
}
