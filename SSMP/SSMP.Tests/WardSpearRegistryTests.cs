using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

public class WardSpearRegistryTests {
    // the Unravelled's spears: scene objects under Boss Scene/Attack Spears, each with its own Control that aims at its
    // game's own hero or a random x (Aim Hero, Aim L, R, M), so in the friend's game they rose up to 3 units from the
    // host's (local/runs/2026-12-01_125355-sweep-pair2, her forced Roar Antic and Roar Tele Antic)
    [Fact]
    public void Her_spears_are_an_entity_kind_under_their_group() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "Ward Boss Spear"));
        Assert.Equal("Attack Spears", entry.GetProperty("parent_name").GetString());
        Assert.Equal(EntityType.WardBossSpear, Enum.Parse<EntityType>(entry.GetProperty("type").GetString()!));
        Assert.Contains("Control", entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }
}
