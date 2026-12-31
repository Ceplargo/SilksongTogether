using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class PlainSpawnsTests {
    [Theory]
    [InlineData(true, false, true)] // an enemy's own object: another entity, its actions are its own
    [InlineData(true, true, false)] // the Last Judge's stomp wave: a pool spawn whose name and FSM match her entry
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void A_plain_spawn_is_not_another_entity(bool registryMatch, bool plainSpawn, bool expected) =>
        Assert.Equal(expected, PlainSpawns.IsEntity(registryMatch, plainSpawn));

    [Theory]
    [InlineData(true, false, false)] // Library_04's Lightbearer Globe Projectile: its name holds the Lightbearer's
    [InlineData(true, true, true)] // one the other games build (an EntitySpawn)
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void A_flung_look_alike_is_sent_as_its_fling(bool registryMatch, bool othersBuild, bool expected) =>
        Assert.Equal(expected, PlainSpawns.FlingSentWhole(registryMatch, othersBuild));

    [Fact]
    public void Remembers_each_plain_spawn_by_its_object() {
        var spawns = new PlainSpawns.Spawned();
        spawns.Add(101);
        Assert.True(spawns.Has(101));
        Assert.False(spawns.Has(102));
        spawns.Add(101);
        Assert.True(spawns.Has(101));
    }

    // 0.7.4: the Lightbearer's globe came in no other game without its line in FlungThrows' table
    [Theory]
    [InlineData("Lampbearer", "Lightbearer Globe Projectile", true, false)]
    [InlineData("Lampbearer", "Lightbearer Globe Projectile(Clone)", true, false)]
    [InlineData("Lampbearer", "Lightbearer", true, true)]
    [InlineData("Lampbearer", "Lightbearer(Clone)", true, true)]
    [InlineData("Lampbearer", "Lightbearer", false, false)]
    [InlineData("Gloomsac", "Gloomfly(Clone)", true, true)]
    public void A_thing_named_after_an_enemy_the_others_can_build_is_not_that_enemy(string type, string name, bool canSpawn, bool builds) =>
        Assert.Equal(builds, PlainSpawns.OthersBuild(System.Enum.Parse<EntityType>(type), name, canSpawn));
}
