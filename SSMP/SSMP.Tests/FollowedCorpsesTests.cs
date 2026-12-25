using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.2) The corpses that fly and burst where the scene host's do.</summary>
public class FollowedCorpsesTests {
    [Theory]
    [InlineData("Corpse Dock Bomber(Clone)", true)]
    [InlineData("Corpse Slab Fly BabyExploder(Clone)", true)] // the Brood Mother's small flies: it bounces, then bursts
    [InlineData("Corpse Slab Fly Broodmaster(Clone)", false)]
    public void These_corpses_follow_the_hosts(string corpse, bool want) =>
        Assert.Equal(want, FollowedCorpses.Has(corpse));

    [Theory]
    [InlineData("Slab Fly Small Fresh", true)]
    [InlineData("Slab Fly Small Fresh (3)", true)]
    [InlineData("Slab Fly Small Fresh (3)(Clone)", true)]
    [InlineData("Slab Fly Small", false)]
    [InlineData("Dock Bomber", false)] // it throws bombs, so it has the component already
    public void An_enemy_that_spawns_nothing_gets_the_component_for_its_corpse(string enemy, bool want) =>
        Assert.Equal(want, FollowedCorpses.NeedsThrown(enemy));
}
