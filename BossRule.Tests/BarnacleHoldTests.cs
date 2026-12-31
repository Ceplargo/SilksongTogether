using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.4) A Swamp Barnacle whose held player goes down lets go by its own steps, wherever its hold has got to.</summary>
public class BarnacleHoldTests {
    [Theory]
    [InlineData("Escape", "Grab Start", "Capture Hero", "Open Maw", "Suck Start", "Check Weight", "Suck Up", "Struggle")]
    // in its mouth the music is muffled: that step gives it back, then throws the hero out
    [InlineData("Unmuffle Music?", "Grab", "Muffle Music?", "Chew Start", "Chewing", "Chew Damage", "Do Struggle")]
    [InlineData("Throw Hero", "Unmuffle Music? 2", "Kill Hornet")]
    public void Each_step_of_the_hold_has_a_way_out(string way, params string[] steps) {
        foreach (var step in steps) Assert.Equal(way, BarnacleHold.Release(step));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Idle")]
    [InlineData("Escape")]
    [InlineData("Throw Hero")]
    [InlineData("Unmuffle Music?")]
    [InlineData("Suck Up Object")] // a bomb on its thread
    [InlineData("Chomp Bomb")]
    [InlineData("Death")]
    public void Out_of_a_hold_it_is_left_alone(string? step) => Assert.Null(BarnacleHold.Release(step));
}
