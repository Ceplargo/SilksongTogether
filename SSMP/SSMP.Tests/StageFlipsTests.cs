using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class StageFlipsTests {
    [Theory]
    [InlineData("Trapper Barb Trap (13)")]
    [InlineData("Intro Barb RA")]
    [InlineData("Art")]  // (0.7.3) the spikes of Silk's floors
    public void A_barb_is_the_way_round_the_hosts_is(string name) {
        // (0.7 sounds B) each game flipped it at random: 31 of 69 lay mirrored in the friend's game
        Assert.Equal(-1.2f, StageFlips.ScaleX(name, 1.2f, true));
        Assert.Equal(1.2f, StageFlips.ScaleX(name, -1.2f, false));
        Assert.Equal(1.2f, StageFlips.ScaleX(name, 1.2f, false));
        Assert.Equal(-1.2f, StageFlips.ScaleX(name, -1.2f, true));
    }

    [Fact]
    public void Another_stage_object_keeps_its_own() {
        Assert.Equal(1f, StageFlips.ScaleX("Trapper Boss Spike (1)", 1f, true));
        Assert.Equal(-1f, StageFlips.ScaleX("Boulder", -1f, false));
    }
}
