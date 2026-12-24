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

    // 0.7.1 looks: after a hang one frame counts as up to 0.33 s (the engine's most), and a bomb that bounces or kicks in
    // it counts it twice; the last update may be 0.07 s old (the friend's bomb armed 1 s early, 2026-12-20_042010-pair2)
    [Fact]
    public void A_box_bombs_timer_outlasts_a_hung_frame() => Assert.True(GivenTimers.ArmsAfter > 2 * 0.34f + 0.07f);

    // 0.7.1 looks: a bomb arms at Timer under 0 inside a box; the friend's copy, a hair inside it as the host's had just
    // left, armed 0.48 s before the host's (2026-12-20_020503-sweep-pair2)
    [Theory]
    [InlineData("Trobbio Bomb(Clone)")]
    [InlineData("Trobbio Cross Bomb(Clone)")]
    public void A_box_bombs_timer_never_runs_out_while_updates_come(string bomb) {
        Assert.Equal(GivenTimers.ArmsAfter, GivenTimers.Given(bomb, "Control", "Timer", -0.2f, 0f));
        Assert.Equal(GivenTimers.ArmsAfter, GivenTimers.Given(bomb, "Control", "Timer", 0.1f, 0.06f));
        Assert.Equal(1.2f, GivenTimers.Given(bomb, "Control", "Timer", 1.2f, 0.06f)); // the host's own, while it has longer
    }

    [Fact]
    public void Only_a_box_bombs_arming_timer_is_held() {
        Assert.Equal(-0.2f, GivenTimers.Given("Trobbio Bomb(Clone)", "Control", "Self Y", -0.2f, 0f));
        Assert.Equal(-0.2f, GivenTimers.Given("Trobbio Bomb(Clone)", "Other", "Timer", -0.2f, 0f));
        Assert.Equal(-0.2f, GivenTimers.Given("Trobbio Tornado(Clone)", "Control", "Timer", -0.2f, 0f));
        // the Bell Eater's warns in a one-frame state no update names: held, his copies never warned (_041330, _041623)
        Assert.Equal(-0.2f, GivenTimers.Given("Giant Centipede Bomb(Clone)", "Control", "Timer", -0.2f, 0f));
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
