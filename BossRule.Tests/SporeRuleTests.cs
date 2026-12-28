using BossRule;
using Xunit;

public class SporeRuleTests {
    [Fact]
    public void A_waiting_spore_starts() => Assert.True(SporeRule.Starts(triggered: false, sinceS: 100f));

    [Theory]
    [InlineData(0f)]
    [InlineData(1.2f)]  // the antic's end, a slow message
    public void The_same_burst_never_starts_twice(float since) => Assert.False(SporeRule.Starts(true, since));

    [Theory]
    [InlineData(3.6f)]  // the other game's grew back first, and its player stands in it still
    [InlineData(4.5f)]
    public void One_growing_back_here_bursts_again_with_the_others(float since) => Assert.True(SporeRule.Starts(true, since));
}
