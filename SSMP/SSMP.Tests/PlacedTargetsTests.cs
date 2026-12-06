using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class PlacedTargetsTests {
    [Fact]
    public void Lost_Laces_slam_tendrils_place_is_sent() =>
        // Boss Control's Slam Tendrils: no entity, not the hero, set once in her Slam state
        Assert.True(PlacedTargets.Sends(everyFrame: false, isHero: false, inRegistry: false));

    [Fact]
    public void An_every_frame_place_is_not() =>
        Assert.False(PlacedTargets.Sends(everyFrame: true, isHero: false, inRegistry: false));

    [Fact]
    public void The_heros_place_is_not() =>
        Assert.False(PlacedTargets.Sends(everyFrame: false, isHero: true, inRegistry: false));

    [Fact]
    public void An_entitys_place_is_not() =>
        Assert.False(PlacedTargets.Sends(everyFrame: false, isHero: false, inRegistry: true));
}
