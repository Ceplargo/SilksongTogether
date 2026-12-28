using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Action;
using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.7.3) names and states as the dumps of Bay_Island_Pillars, Bay_Island_Tavern and Bay_Cave_11 have them. No entry: each
// game ran its own Huge Gull and its own kelp hulk, one alive after the other was beaten (NOTES 3544)
public class HugeGullRegistryTests {
    [Theory]
    [InlineData("Bay Gull Huge", "BayGullHuge", "Check Tele Out")]
    [InlineData("Bay Gull Huge", "BayGullHuge", "Check Tele Out - Tavern")]  // the one on the tavern has no other
    [InlineData("Bay Gull Small Summoner", "BayGullSummoner", "Control")]
    [InlineData("Bay Gull Small Summon Variant", "BayGullSummoned", "Control")]
    [InlineData("Bay Pirate Hulk Kelp Variant", "BayPirateHulkKelp", "Spawn Bombs")]
    [InlineData("Bay Pirate Hulk Kelp Egg Summoner", "BayPirateHulkEggs", "Control")]
    public void They_are_entity_kinds(string name, string type, string fsm) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == name));
        Assert.Equal(type, entry.GetProperty("type").GetString());
        Assert.True(Enum.TryParse<EntityType>(type, out _));
        Assert.Contains(fsm, entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }

    [Theory]
    [InlineData("Lifeblood Boss")]  // the Blue Whale, the Blue Angel
    [InlineData("Boss Pirate")]
    [InlineData("BayPirateFight")]  // the Pirate Hulks
    public void Their_music_has_a_number(string cue) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "music-data.json")));
        Assert.Contains(cue, json.RootElement.GetProperty("Item1").EnumerateArray().Select(e => e.GetProperty("Name").GetString()));
        var all = json.RootElement.GetProperty("Item1").GetArrayLength() + json.RootElement.GetProperty("Item2").GetArrayLength();
        Assert.True(all < 256, $"{all} names: a cue is sent as one byte");
    }

    [Fact]
    public void A_called_gull_is_built_in_every_game() {
        Assert.Equal("Bay Gull Small Summon Variant", EntitySpawnRules.PrefabName(EntityType.BayGullSummoned));
    }

    [Fact]
    public void Her_globs_follow_the_scene_hosts() {
        Assert.True(FlungThrows.Has("Bay Gull Huge"));
        Assert.True(FlungThrows.ThrownBy("Bay Gull Huge", "Bay Gull Huge"));
        Assert.True(FlungThrows.IsFlungObject("Bay Gull Huge", "Bay Gull Glob(Clone)"));
        Assert.False(FlungThrows.IsFlungObject("Bay Gull Huge", "Bay Gull Small Summon Variant(Clone)"));
    }
}
