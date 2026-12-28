using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.7.3, Sea of Sorrow) the tiny jellies: one placed in the Bay's caves, one thrown by the Pirate Hulk, one hatched
public class JellyRegistryTests {
    // the entry of the longest name an object's holds (EntityRegistry's rule)
    private static string? TypeOf(string name) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        return json.RootElement.EnumerateArray()
            .Where(e => name.Contains(e.GetProperty("base_object_name").GetString()!) &&
                        e.GetProperty("fsm_names").EnumerateArray().Select(f => f.GetString()).SequenceEqual(["Control"]))
            .OrderByDescending(e => e.GetProperty("base_object_name").GetString()!.Length)
            .Select(e => e.GetProperty("type").GetString()).FirstOrDefault();
    }

    [Theory]
    [InlineData("Bay Jelly Tiny (8)", "BayJellyTiny")]
    [InlineData("Bay Jelly Tiny Recycle Variant(Clone)", "BayJellyTinyRecycle")]
    [InlineData("Bay Jelly Tiny EggHatch Variant(Clone)", "BayJellyTinyEgg")]
    public void Each_tiny_jelly_is_an_entity_of_its_own_kind(string name, string type) {
        Assert.Equal(type, TypeOf(name));
        Assert.True(Enum.TryParse<EntityType>(type, out _));
    }

    [Theory]
    [InlineData("BayJellyTinyRecycle", "Bay Jelly Tiny Recycle Variant")]
    [InlineData("BayJellyTinyEgg", "Bay Jelly Tiny EggHatch Variant")]
    public void A_thrown_or_hatched_jelly_comes_from_the_pool_in_the_other_games(string type, string prefab) {
        Assert.True(Enum.TryParse<EntityType>(type, out var kind));
        Assert.Equal(prefab, EntitySpawnRules.PrefabName(kind));
        Assert.False(EntitySpawnRules.Instantiates(kind));
    }

    // its Fire bursts on DAMAGED HERO, which only the game of the player it hit sends to its own jelly
    [Theory]
    [InlineData("BayJellyTiny", true)]
    [InlineData("BayJellyTinyRecycle", true)]
    [InlineData("BayJellyTinyEgg", true)]
    [InlineData("Driftlin", false)]
    public void A_jelly_that_hits_another_player_tells_the_room_runner(string type, bool expected) {
        Assert.True(Enum.TryParse<EntityType>(type, out var kind));
        Assert.Equal(expected, HeroHits.Shares(kind));
    }
}
