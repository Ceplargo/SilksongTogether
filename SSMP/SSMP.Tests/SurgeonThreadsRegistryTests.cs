using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

public class SurgeonThreadsRegistryTests {
    // (0.5.1 enemies A) the Surgeon's Attack Threads run their own Threads FSM, started by the parent's Attack FSM's
    // event; a copy runs no parent FSM, so the friend's threads never showed or sounded while their Hero Damager hit
    // (Ward_09, 13 of 14 and 15 of 15 Threads Appear missing; NOTES 942)
    [Fact]
    public void Its_attack_threads_are_a_child_of_the_surgeon() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entries = json.RootElement.EnumerateArray().ToArray();
        var parent = Assert.Single(entries.Where(e => e.GetProperty("base_object_name").GetString() == "Song Pilgrim 02"));
        Assert.True(parent.TryGetProperty("children", out var children), "the Surgeon's Attack Threads are not registered");
        var child = Assert.Single(children.EnumerateArray());
        Assert.Equal("Attack Threads", child.GetProperty("base_object_name").GetString());
        Assert.Equal("Song Pilgrim 02", child.GetProperty("parent_name").GetString());  // Contains: the Dummy's too
        Assert.Equal(EntityType.Surgeon, Enum.Parse<EntityType>(child.GetProperty("type").GetString()!));
        Assert.Contains("Threads", child.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }
}
