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

    [Fact]
    public void The_Cogwork_Dancers_blade_ball_goes_on_the_copys_own_dancer() =>
        Assert.True(PlacedTargets.OnOwnTarget(hangsOnTarget: true));

    [Fact]
    public void The_Dock_Guard_Slashers_projectile_goes_to_the_hosts_place() => // it lies in the room, not in his hand
        Assert.False(PlacedTargets.OnOwnTarget(hangsOnTarget: false));

    // (0.7.2) the Ant Trapper's leaps: SetPosition (0, -8) in Self, under Boss Scene
    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)] // a world place is one already
    [InlineData(true, false, true, false)] // another object's: the copy's variable may hold the original
    [InlineData(true, true, false, false)] // a child of the copy, or no enemy: local to the same parent in every game
    public void An_enemys_own_local_place_goes_as_a_world_place(bool self, bool ownObject, bool hasOwnCopy, bool asWorld) =>
        Assert.Equal(asWorld, PlacedTargets.AsWorld(self, ownObject, hasOwnCopy));
}
