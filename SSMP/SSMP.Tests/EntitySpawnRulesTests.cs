using System;
using SSMP.Game.Client.Entity;
using Xunit;

public class EntitySpawnRulesTests {
    [Theory]
    [InlineData("GrassBall", "Grass Ball")]
    [InlineData("WoodWasp", "Shellwood Wasp")]
    [InlineData("ShellwoodHive", null)]
    [InlineData("MossBoneCocoon", null)]
    public void Only_supported_spawn_types_choose_their_native_prefab(string type, string? expected) =>
        Assert.Equal(expected, EntitySpawnRules.PrefabName(Enum.Parse<EntityType>(type)));

    [Theory]
    [InlineData("WoodWasp", false, true)]
    [InlineData("WoodWasp", true, false)]
    [InlineData("GrassBall", false, false)]
    [InlineData("ShellwoodHive", false, false)]
    public void Only_early_created_wasps_wait_for_the_room_role(string type, bool known, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.WaitsForSceneRole(Enum.Parse<EntityType>(type), known));

    [Fact]
    public void Unknown_wire_type_cannot_spawn_an_arbitrary_prefab() =>
        Assert.Null(EntitySpawnRules.PrefabName((EntityType)ushort.MaxValue));

    // (0.6 enemies A) Library_06's Scrollkeeper buddy: missing whole in the friend's game
    [Fact]
    public void A_scrollkeepers_buddy_is_a_lightbearer_spawn() =>
        Assert.Equal("Lightbearer", EntitySpawnRules.PrefabName(EntityType.Lampbearer));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void An_early_buddy_waits_for_the_room_role(bool known, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.WaitsForSceneRole(EntityType.Lampbearer, known));

    [Theory]
    [InlineData("Lampbearer", "Lightbearer(Clone)", true)]
    [InlineData("Lampbearer", "Lightbearer Globe Projectile(Clone)", false)]
    [InlineData("Lampbearer", "Lightbearer Globe Projectile", false)]
    [InlineData("WoodWasp", "Shellwood Wasp(Clone)", true)]
    public void Only_the_buddy_itself_goes_as_a_lightbearer_spawn(string type, string name, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.SpawnsObject(Enum.Parse<EntityType>(type), name));

    [Theory]
    [InlineData("WoodWasp", true)]
    [InlineData("Lampbearer", true)]
    [InlineData("GrassBall", false)]
    public void Created_spawns_are_instantiated_and_pooled_ones_spawned(string type, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.Instantiates(Enum.Parse<EntityType>(type)));
}
