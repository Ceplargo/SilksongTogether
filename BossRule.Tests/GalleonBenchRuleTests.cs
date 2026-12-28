using BossRule;
using Xunit;

namespace BossRule.Tests;

public class GalleonBenchRuleTests {
    [Fact]
    public void The_galleons_bench_is_shut_in_once_the_engine_is_broken() =>
        Assert.True(GalleonBenchRule.ShutIn(true, "Bay_Ship_09"));

    [Theory]
    [InlineData(false, "Bay_Ship_09")]  // the engine whole: the bench is an ordinary one
    [InlineData(true, "Bay_Ship_01")]  // the galleon's other bench
    [InlineData(true, "Bay_Ship_08")]  // moved already
    [InlineData(true, null)]  // no save loaded
    public void Any_other_respawn_stays(bool broken, string? room) => Assert.False(GalleonBenchRule.ShutIn(broken, room));
}
