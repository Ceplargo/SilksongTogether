using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.3) The Blue Angel's lens grab: a hero it kills lies in reach, and she fights on.</summary>
public class AngelGrabTests {
    [Fact]
    public void Every_step_that_has_the_hero_is_ended_by_her_own_release() {
        foreach (var step in new[] { "Catch Effect", "Grab", "Damage Cutscene", "Deal Damage", "Kill Hero" }) {
            Assert.True(AngelGrab.Holds("Grab Cutscene Control", step), step);
            Assert.False(AngelGrab.Holds("Swamp Barnacle", step), step);
        }

        foreach (var step in new[] { "Init", "Idle", "Release Hero" }) Assert.False(AngelGrab.Holds("Grab Cutscene Control", step), step);
    }

    [Fact]
    public void A_downed_hero_is_not_caught_again() {
        Assert.True(AngelGrab.Refuses("HORNET CAUGHT".GetHashCode(), down: true));
        Assert.False(AngelGrab.Refuses("HORNET CAUGHT".GetHashCode(), down: false));
        Assert.False(AngelGrab.Refuses("BOSS DEFEATED".GetHashCode(), down: true));
    }

    // the hold's scene runs in the caught hero's own game: gone with its player, nobody sends her the end
    [Fact]
    public void She_waits_for_a_hold_only_while_its_scene_runs_here() {
        Assert.True(AngelGrab.WaitsForNobody("Grab Wait", "Idle"));
        Assert.False(AngelGrab.WaitsForNobody("Grab Wait", "Damage Cutscene"));
        Assert.False(AngelGrab.WaitsForNobody("Grabbing Hero", "Idle"));
        Assert.False(AngelGrab.WaitsForNobody("Start Idle", "Idle"));
    }
}
