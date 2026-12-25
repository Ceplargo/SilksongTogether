using SSMP.Game.Client.Entity.Action;
using Xunit;

public class RepeatedShakesTests {
    // (0.7 looks, C8) Bonetown's rumble: a copy's repeating shake goes on past the old cap while its object is there
    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    [InlineData(100)]
    [InlineData(1000)]
    public void Goes_on_while_its_object_is_there(int made) => Assert.True(RepeatedShakes.Continues(made, true));

    // (0.7.2) the Swamp Barnacle's chewing: its state left and entered again within a frame starts the same action again
    [Fact]
    public void The_same_action_started_again_ends_its_earlier_shakes() {
        var chewing = new object();
        Assert.True(RepeatedShakes.Replaces(chewing, chewing));
        Assert.False(RepeatedShakes.Replaces(chewing, new object()));
        Assert.False(RepeatedShakes.Replaces(null, null));
    }

    // and stops once its FSM's object is gone
    [Fact]
    public void Stops_with_its_object() => Assert.False(RepeatedShakes.Continues(5, false));
}
