using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class VinePustulesTests {
    [Theory]
    [InlineData("Lifeblood Vines Parent", true)]
    [InlineData("Lifeblood Vines Parent (8)", true)]
    [InlineData("Lifeblood Vines Set B", false)]
    [InlineData("Spike Floor 1", false)]
    public void Only_her_vines_are_watched(string name, bool vine) {
        Assert.Equal(vine, VinePustules.IsVine(name));
    }

    [Theory]
    [InlineData("Grow Regular", true)]
    [InlineData("Grow Alt", true)]
    [InlineData("Pause", false)]
    [InlineData("Idle", false)]
    [InlineData("Destroy", false)]
    [InlineData(null, false)]
    public void A_growth_is_one_of_two_states(string? state, bool grows) {
        Assert.Equal(grows, VinePustules.Grows(state));
    }

    [Theory]
    [InlineData("Active", true)]
    [InlineData("Sizzle", true)]  // about to burst: still out
    [InlineData("Dormant", false)]
    [InlineData("Spit Projectiles", false)]  // it burst here first
    [InlineData("Explode Effect", false)]  // broken here already
    [InlineData(null, false)]
    public void A_break_is_taken_while_the_pustule_is_out(string? state, bool takes) {
        Assert.Equal(takes, VinePustules.Takes(state, 100, 100));
    }

    [Theory]
    [InlineData(140, 100, true)]
    [InlineData(99, 100, false)]  // of the growth before, come late
    [InlineData(20, 65500, true)]  // the numbers go round
    [InlineData(65500, 20, false)]
    public void A_late_break_never_pops_the_next_growths(int seen, int grew, bool takes) {
        Assert.Equal(takes, VinePustules.Takes("Active", (ushort) seen, (ushort) grew));
    }

    [Fact]
    public void A_vine_that_does_not_grow_here_takes_none() {
        Assert.False(VinePustules.Takes("Active", 100, null));
    }
}
