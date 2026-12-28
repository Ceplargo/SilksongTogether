using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.3, NOTES 3682) The submersible leaves once every player has walked on.</summary>
public class SubLeaveRuleTests {
    [Theory]
    [InlineData(60, 9, false, false)]  // on its deck
    [InlineData(60, 9, true, false)]  // back on it, or put back beside it
    [InlineData(80, 20, false, true)]  // in the trigger
    [InlineData(80, 10, false, false)]  // fell below it before it was touched
    [InlineData(80, 10, true, true)]  // fell below it on the way back
    [InlineData(898, 5, false, true)]  // came in at the room's far end
    [InlineData(66, 5, true, true)]  // drowned beyond it, and drifting past
    [InlineData(66, 5, false, false)]
    public void A_player_has_walked_on_from_the_trigger_until_they_are_before_it(float x, float y, bool was, bool on) =>
        Assert.Equal(on, SubLeaveRule.On(x, y, 74.4f, 86.7f, 13.3f, 6f, was));
}
