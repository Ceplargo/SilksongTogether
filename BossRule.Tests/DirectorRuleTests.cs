using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.7 sounds A, NOTES 2028: the friend who took Coral_11 over mid-fight had its Boss AI start the fight over (Start
// Pause, then Double V), and Double V's ATTACK VL sent Driller A mid-Stomp Aim out past the wall for good.
public class DirectorRuleTests {
    [Fact]
    public void A_takeover_mid_fight_with_the_director_asleep_arms_the_hold() {
        Assert.True(DirectorRule.Arms("Battle Start", "Dormant"));
        // the takeover's own frame: SSMP gives the Drillers back, one enters Away and sends START (run 2026-12-10_124929)
        Assert.True(DirectorRule.Arms("Battle Start", "Start Pause"));
        // before the fight (the room's own start runs the opener) and after its end (Kill Final Driller) it is left alone
        Assert.False(DirectorRule.Arms("Arena Start", "Dormant"));
        Assert.False(DirectorRule.Arms("Kill Final Driller", "Dormant"));
        Assert.False(DirectorRule.Arms(null, "Dormant"));
        // a director already running in this game is the game's own
        Assert.False(DirectorRule.Arms("Battle Start", "Wait For Ready"));
        Assert.False(DirectorRule.Arms("Battle Start", null));
    }

    [Fact]
    public void The_armed_directors_start_over_waits_for_both_drillers() {
        Assert.Equal("Wait For Ready", DirectorRule.Held("Start Pause"));
        Assert.Null(DirectorRule.Held("Dormant"));
        Assert.Null(DirectorRule.Held("Double V"));
        Assert.Null(DirectorRule.Held("Choice"));
        Assert.Null(DirectorRule.Held(null));
    }
}
