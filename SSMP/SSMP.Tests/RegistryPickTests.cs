using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

// (0.6 test PC opt-204) TryGetEntry reads an object's name once (RegistryPick): the registry's picks stay the same
public class RegistryPickTests {
    private record Entry(string BaseName);

    private static readonly Entry[] Registry = ReadRegistry();

    private static Entry[] ReadRegistry() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        return json.RootElement.EnumerateArray().Select(e => new Entry(e.GetProperty("base_object_name").GetString()!)).ToArray();
    }

    private static Entry? Pick(string name, Func<Entry, bool>? passes = null) =>
        RegistryPick.Longest(name, Registry, e => e.BaseName, passes ?? (_ => true));

    [Fact]
    public void Each_registry_entry_picks_itself_for_its_own_name_and_a_numbered_copy() {
        Assert.Equal(299, Registry.Length);  // 266, and 0.7.3's three tiny jellies, six pirates, 13 other sea creatures, Blue Angel, her bubble, the Blue Whale, what drops her boulders, the Huge Gull's three, the kelp hulk's two, the captain and his flares
        foreach (var entry in Registry) {
            Assert.Same(entry, Pick(entry.BaseName));
            Assert.Same(entry, Pick(entry.BaseName + " (3)"));
        }
    }

    [Fact]
    public void The_longest_base_name_inside_the_name_wins() {
        Assert.Equal("Bone Hunter Fly Chief", Pick("Bone Hunter Fly Chief (1)")!.BaseName);
        Assert.Equal("Understore Mite Giant", Pick("Understore Mite Giant")!.BaseName);
        Assert.Equal("Coral Conch Driller", Pick("Coral Conch Driller 2")!.BaseName);
        Assert.Null(Pick("Hero_Hornet(Clone)"));
    }

    [Fact]
    public void An_entry_its_filters_turn_away_leaves_the_next_longest() {
        Assert.Equal("Bone Hunter Fly", Pick("Bone Hunter Fly Chief", e => e.BaseName != "Bone Hunter Fly Chief")!.BaseName);
        Assert.Equal("Bone Hunter", Pick("Bone Hunter Fly Chief", e => e.BaseName.Length <= 11)!.BaseName);
    }

    [Fact]
    public void An_empty_base_name_never_wins_and_a_tie_keeps_the_first() {
        var empty = new Entry("");
        Assert.Null(RegistryPick.Longest("Anything", new[] { empty }, e => e.BaseName, _ => true));
        var first = new Entry("Fly");
        var second = new Entry("Fly");
        Assert.Same(first, RegistryPick.Longest("Fly 1", new[] { first, second }, e => e.BaseName, _ => true));
    }

    [Fact]
    public void The_name_is_read_once() => Assert.True(RegistryPick.ReadsNameOnce());
}
