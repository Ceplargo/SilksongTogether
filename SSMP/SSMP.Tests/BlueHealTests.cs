using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.3) A blue enemy's copy heals as the scene host's does (BlueHeal).</summary>
public class BlueHealTests {
    [Fact]
    public void ACopyHasNoHealOfItsOwn() {
        Assert.False(BlueHeal.HealsAlone(copy: true));
        Assert.True(BlueHeal.HealsAlone(copy: false));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(3, true)] // the last heal, up to its most
    [InlineData(0, false)]
    [InlineData(-5, false)] // a hit
    [InlineData(40, false)] // a clam grown back, a jelly out of the pool
    public void OnlyAHealShows(int change, bool shows) => Assert.Equal(shows, BlueHeal.Shows(change, healAmount: 5));

    [Theory]
    [InlineData(20, 25, true)]
    [InlineData(25, 25, false)] // no heal this frame
    [InlineData(25, 20, false)]
    public void AHealIsToldAsItComes(int before, int after, bool told) => Assert.Equal(told, BlueHeal.TellsNow(before, after));
}
