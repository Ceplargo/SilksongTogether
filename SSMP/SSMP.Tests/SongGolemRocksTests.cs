using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class SongGolemRocksTests {
    // (0.7 hits) the three pools of the Bone_East_08 dump, each holding SG Lava Rock to SG Lava Rock (3) and Dummy objects
    [Theory]
    [InlineData("Lava Rocks/Rocks L/Rock Pool", "SG Lava Rock")]
    [InlineData("Lava Rocks/Rocks M/Rock Pool", "SG Lava Rock (2)")]
    [InlineData("Lava Rocks/Rocks R/Rock Pool", "SG Lava Rock (3)")]
    public void Each_pools_rocks_are_followed(string pool, string child) {
        Assert.Contains(pool, SongGolemRocks.Pools);
        Assert.True(SongGolemRocks.Follows(pool, child));
    }

    [Theory]
    [InlineData("Lava Rocks/Rocks L/Rock Pool", "Dummy")]
    [InlineData("Lava Rocks/Rocks R/Rock Pool", "Dummy (1)")]
    public void A_pools_dummy_is_not(string pool, string child) => Assert.False(SongGolemRocks.Follows(pool, child));

    // another stage's children keep the old rule: every child followed (the Skull King's boulders, the Beastfly's cages)
    [Fact]
    public void Another_stages_children_are_all_followed() =>
        Assert.True(SongGolemRocks.Follows("Boulders Battle", "Dummy"));

    // (0.7 looks, NOTES 2217) her copy's copied DROP to a rock stage is not sent: the follow carries the rocks
    [Theory]
    [InlineData("Rocks L")]
    [InlineData("Rocks M")]
    [InlineData("Rocks R")]
    public void A_copied_event_to_a_rock_stage_is_not_sent(string stage) =>
        Assert.False(SongGolemRocks.Sends(SongGolemRocks.StagesParent, stage));

    // every other target keeps today's rule: an object of that name elsewhere, the pools, the rocks, other rooms' targets
    [Theory]
    [InlineData("Boss Scene", "Rocks L")]
    [InlineData("Rocks L", "Rock Pool")]
    [InlineData("Rock Pool", "SG Lava Rock")]
    [InlineData("Battle Scene", "Lava Rocks")]
    [InlineData(null, "Rocks M")]
    public void Any_other_target_is(string? parent, string name) => Assert.True(SongGolemRocks.Sends(parent, name));

    [Fact]
    public void Its_rocks_rest_in_dormant() {
        Assert.Equal("song_golem", SongGolemRocks.Enemy);
        Assert.Equal("Dormant", SongGolemRocks.AtRest);
        Assert.Equal(3, SongGolemRocks.Pools.Length);
    }
}
