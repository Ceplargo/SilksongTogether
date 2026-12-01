using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

public class SilkBladeRegistryTests {
    // Grand Mother Silk's six finger blades: scene objects under her Hand L and Hand R, each game running its own
    // (random swipe side, targets and waits), so her left hand swiped the other way in the friend's game (NOTES 822)
    [Fact]
    public void Her_finger_blades_are_an_entity_kind_under_both_hands() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "Finger Blade"));
        var parent = entry.GetProperty("parent_name").GetString()!;
        Assert.Contains(parent, "Hand L");  // matched by Contains: both hands
        Assert.Contains(parent, "Hand R");
        Assert.Equal(EntityType.SilkFingerBlade, Enum.Parse<EntityType>(entry.GetProperty("type").GetString()!));
        Assert.Contains("Control", entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }
}
