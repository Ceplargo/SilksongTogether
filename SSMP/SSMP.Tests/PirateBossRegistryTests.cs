using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.7.3) names and machines as the dumps of Bay_01 (Bay_01_boss) and Bay_Treasure_Island have them. No entry: each game
// ran its own captain and won alone (NOTES 3540)
public class PirateBossRegistryTests {
    [Theory]
    [InlineData("Bay Pirate Boss", "BayPirateBoss", "Death Check")]
    [InlineData("Flare Dropper", "BayFlareDropper", "Control")]
    public void They_are_entity_kinds(string name, string type, string fsm) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == name));
        Assert.Equal(type, entry.GetProperty("type").GetString());
        Assert.True(Enum.TryParse<EntityType>(type, out _));
        // one machine alone: "Control" on his own entry would take his cannonballs ("Bay Pirate Boss Cannonball") for him
        Assert.Equal(new[] { fsm }, entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public void The_flares_that_fall_in_his_last_part_are_the_scene_hosts() {
        Assert.True(FlungThrows.ThrownBy("Flare Dropper", "Flare Dropper"));
        Assert.True(FlungThrows.IsFlungObject("Flare Dropper", "Pirate_Flare(Clone)"));
    }

    [Theory]
    [InlineData("Bay Pirate Boss", true)]  // his talks look for the arena, its camera places and blockers above him
    [InlineData("Spinner Boss", false)]    // every other copy's children find what they always did
    [InlineData(null, false)]
    public void A_talk_on_his_copy_finds_the_stage_above_the_original(string? original, bool finds) =>
        Assert.Equal(finds, CopyParents.Finds(original));
}
