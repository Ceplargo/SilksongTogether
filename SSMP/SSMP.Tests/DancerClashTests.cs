using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

// (0.7.1 hits, NOTES 2839) The Cogwork Dancers' Clashers run their own Do Clash FSM on a trigger between the two dancers.
// Each game's copies touched at their own places, so the clink, the flash and the Tiny Shake came in one game alone
public class DancerClashTests {
    [Theory]
    [InlineData("Dancer A")]
    [InlineData("Dancer B")]
    public void A_dancers_clasher_is_its_child_entity(string dancer) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var parent = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == dancer));
        Assert.True(parent.TryGetProperty("children", out var children), "its Clasher is not registered");
        var child = Assert.Single(children.EnumerateArray());
        Assert.Equal("Clasher", child.GetProperty("base_object_name").GetString());
        Assert.Equal(dancer, child.GetProperty("parent_name").GetString());
        Assert.Equal(EntityType.CogworkDancers, Enum.Parse<EntityType>(child.GetProperty("type").GetString()!));
        Assert.Equal(["Do Clash"], child.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }

    // State 3 stores the Clasher in Self, where the clink plays; a copy whose Self is empty stays silent
    [Fact]
    public void Its_copy_knows_itself() => Assert.True(TakeoverStates.InitsLikeDeparents("state 3", "Do Clash", "Clasher"));

    [Theory]
    [InlineData("state 2", "Do Clash", "Clasher")]
    [InlineData("state 3", "Control", "Clasher")]
    [InlineData("state 3", "Do Clash", "Dancer A")]
    public void No_other_state_does(string state, string fsm, string entity) =>
        Assert.False(TakeoverStates.InitsLikeDeparents(state, fsm, entity));
}
