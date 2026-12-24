using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

public class FatherArmsRegistryTests {
    // (0.7.1 looks) the Father of the Flame's four Brazier Arms run their own wisp_brazier_arm FSM, lit by an event his
    // Intro registers, which no copy sends: in the other game they stayed Dormant all fight (no glow, no hit, no break)
    // while the room's game counted them down (NOTES 3178)
    [Fact]
    public void His_brazier_arms_are_children_of_the_father_of_the_flame() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var parent = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "Wisp Pyre Effigy"));
        Assert.True(parent.TryGetProperty("children", out var children), "his Brazier Arms are not registered");
        var child = Assert.Single(children.EnumerateArray());
        Assert.Equal("Brazier Arm", child.GetProperty("base_object_name").GetString());  // Contains: BL, BR, TL and TR
        Assert.Equal("Wisp Pyre Effigy", child.GetProperty("parent_name").GetString());
        Assert.Equal(EntityType.FatherOfTheFlame, Enum.Parse<EntityType>(child.GetProperty("type").GetString()!));
        Assert.Contains("wisp_brazier_arm", child.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }
}
