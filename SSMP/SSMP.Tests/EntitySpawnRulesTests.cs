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

    // (0.7.1 hits) Song_03's called Song Handmaiden: missing in the game of a player who came in after she was made
    [Fact]
    public void A_called_handmaiden_is_a_song_handmaiden_spawn_held_for_the_room_role() {
        Assert.Equal("Song Handmaiden", EntitySpawnRules.PrefabName(EntityType.Clawmaiden));
        Assert.True(EntitySpawnRules.WaitsForSceneRole(EntityType.Clawmaiden, false));
        Assert.False(EntitySpawnRules.WaitsForSceneRole(EntityType.Clawmaiden, true));
        Assert.True(EntitySpawnRules.Instantiates(EntityType.Clawmaiden));
    }

    // (0.7.1 looks) Abyss_05's cocoons make their Gloomflies switched off: hatched, one was in the runner's game alone
    [Fact]
    public void A_cocoons_gloomfly_is_a_spawn_the_other_games_build() {
        Assert.Equal("Gloomfly", EntitySpawnRules.PrefabName(EntityType.Gloomsac));
        Assert.True(EntitySpawnRules.WaitsForSceneRole(EntityType.Gloomsac, false));
        Assert.False(EntitySpawnRules.WaitsForSceneRole(EntityType.Gloomsac, true));
        Assert.True(EntitySpawnRules.Instantiates(EntityType.Gloomsac));
        Assert.True(EntitySpawnRules.SpawnsObject(EntityType.Gloomsac, "Gloomfly(Clone)", "Gloomfly Cocoon L"));
        Assert.False(EntitySpawnRules.SpawnsObject(EntityType.Gloomsac, "Gloomfly Cocoon L(Clone)", "Gloomfly Cocoon L"));
        // Abyss_02b's Gloom Beasts make theirs to wait in a folder: as spawns, all eight were out as the room loaded
        Assert.False(EntitySpawnRules.SpawnsObject(EntityType.Gloomsac, "Gloomfly(Clone)", "Gloom Beast (1)"));
    }

    [Theory]
    [InlineData("Song Handmaiden(Clone)", true)]
    [InlineData("Song Handmaiden SpriteCache(Clone)", false)]
    public void Only_the_handmaiden_herself_goes_as_her_spawn(string name, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.SpawnsObject(EntityType.Clawmaiden, name));

    [Theory]
    [InlineData("WoodWasp", true)]
    [InlineData("Lampbearer", true)]
    [InlineData("GrassBall", false)]
    public void Created_spawns_are_instantiated_and_pooled_ones_spawned(string type, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.Instantiates(Enum.Parse<EntityType>(type)));
}
