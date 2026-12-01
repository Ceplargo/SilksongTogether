using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

public class SinnerPinRegistryTests {
    // the First Sinner's pin projectiles: scene objects under Boss Scene/Pin Projectiles, whose Pattern Control picks
    // the pins, places and angles at random in each game (NOTES 823)
    [Fact]
    public void Her_pins_are_an_entity_kind_under_their_group() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "FW Pin Projectile"));
        Assert.Equal("Pin Projectiles", entry.GetProperty("parent_name").GetString());
        Assert.Equal(EntityType.FirstSinnerPin, Enum.Parse<EntityType>(entry.GetProperty("type").GetString()!));
        Assert.Contains("Control", entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }
}
