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

    // and stops once its FSM's object is gone
    [Fact]
    public void Stops_with_its_object() => Assert.False(RepeatedShakes.Continues(5, false));
}
