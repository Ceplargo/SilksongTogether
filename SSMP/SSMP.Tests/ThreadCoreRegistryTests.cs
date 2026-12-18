using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

public class ThreadCoreRegistryTests {
    // (0.6 enemies A) the Black Thread Cores (Black_Thread_Core, Black_Thread_Core_Citadel, 45 rooms in an Act 3 save) were
    // no entity, so each game ran its own: its own whips and shots at its own hero, its own health, and the host's kill
    // left the friend's core out and attacking (NOTES 1077; local/runs/2026-12-03_224937-enemies, Weave_03)
    [Fact]
    public void The_thread_cores_are_an_entity_kind_with_their_shot() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "Black_Thread_Core"));
        Assert.Equal(EntityType.BlackThreadCore, Enum.Parse<EntityType>(entry.GetProperty("type").GetString()!));
        Assert.Contains("FSM", entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
        // the Shot state switches on Abyss Shot Attack, whose own Control aims at its game's hero with a random spread
        var shot = Assert.Single(entry.GetProperty("children").EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "Abyss Shot Attack"));
        Assert.Equal("Black_Thread_Core", shot.GetProperty("parent_name").GetString());
        Assert.Contains("Control", shot.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }
}
