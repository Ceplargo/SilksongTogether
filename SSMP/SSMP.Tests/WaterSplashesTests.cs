using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class WaterSplashesTests {
    private static readonly (float, float)[] Regions = [(10f, 2f), (60f, 2f), (60f, 9f)];

    // NOTES 2747: the Swamp Goomba's drowning splashed in the host's game alone
    [Fact]
    public void The_copy_splashes_into_the_region_at_the_hosts_place() =>
        Assert.Equal(1, WaterSplashes.At(Regions, 60f, 2.01f));

    [Fact]
    public void A_region_above_another_is_told_apart() => Assert.Equal(2, WaterSplashes.At(Regions, 60f, 9f));

    [Fact]
    public void No_region_there_gives_no_splash() => Assert.Equal(-1, WaterSplashes.At(Regions, 30f, 2f));
}
