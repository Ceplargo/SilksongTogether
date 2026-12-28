using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

// (0.7.3, Sea of Sorrow) the Bay's pirates: names and FSMs as in the room dumps (2026-12-25)
public class PirateRegistryTests {
    private static readonly string[] Walker = ["Control", "harpoon_evade"];
    private static readonly string[] Flyer = ["Control", "Fly Anim", "Wind Control", "flyer_go_up_response", "harpoon_evade"];
    private static readonly string[] Hulk = ["Control", "Climb Step", "harpoon_evade"];

    // EntityRegistry's rule: the longest name the object's holds, of the entries with one of its FSMs
    private static EntityType? TypeOf(string name, string[] fsms) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = json.RootElement.EnumerateArray()
            .Where(e => name.Contains(e.GetProperty("base_object_name").GetString()!) &&
                        e.GetProperty("fsm_names").EnumerateArray().Any(f => fsms.Contains(f.GetString())))
            .OrderByDescending(e => e.GetProperty("base_object_name").GetString()!.Length)
            .Select(e => e.GetProperty("type").GetString()).FirstOrDefault();
        return entry == null ? null : Enum.Parse<EntityType>(entry);
    }

    [Theory]
    [InlineData("Bay Pirate Bomber (1)", "BayPirateBomber")]
    [InlineData("Bay Pirate Crab", "BayPirateCrab")]
    [InlineData("Bay Pirate Crab Kelp Variant", "BayPirateCrab")]
    [InlineData("Bay Pirate Hookshot (6)", "BayPirateHookshot")]
    [InlineData("Bay Pirate Hookshot (2) Ring", "BayPirateHookshot")]
    [InlineData("Bay Pirate Hookshot Return", "BayPirateHookshot")]
    [InlineData("Bay Pirate Hookshot Kelp Variant (1)", "BayPirateHookshot")]
    public void Each_walking_pirate_is_an_entity(string name, string type) =>
        Assert.Equal(type, TypeOf(name, Walker)?.ToString());

    [Theory]
    [InlineData("Bay Pirate Cannon (2)", "BayPirateCannon")]
    [InlineData("Bay Pirate Cannon - Shard Reactor", "BayPirateCannon")]
    [InlineData("Bay Pirate Cannon Return", "BayPirateCannon")]
    [InlineData("Bay Pirate Cannon Spawn Fail", "BayPirateCannon")]
    [InlineData("Bay Pirate Cannon Kelp Variant", "BayPirateCannon")]
    [InlineData("Bay Pirate Hook Fly Variant (1)", "BayPirateHookFly")]
    [InlineData("Bay Pirate Hook Fly Variant Ring", "BayPirateHookFly")]
    [InlineData("Bay Pirate Hook Fly Kelp Variant", "BayPirateHookFly")]
    public void Each_flying_pirate_is_an_entity(string name, string type) =>
        Assert.Equal(type, TypeOf(name, Flyer)?.ToString());

    [Fact]
    public void The_plain_hulk_is_an_entity() => Assert.Equal("BayPirateHulk", TypeOf("Bay Pirate Hulk", Hulk)?.ToString());

    // the bosses' own forms have their own entries, and the summoner is an egg machine with no health
    [Fact]
    public void The_hulks_entry_leaves_its_boss_form_and_its_summoner() {
        Assert.NotEqual("BayPirateHulk", TypeOf("Bay Pirate Hulk Kelp Variant",
            ["Control", "Spawn Bombs", "Stun Control", "harpoon_evade"])?.ToString());
        Assert.NotEqual("BayPirateHulk", TypeOf("Bay Pirate Hulk Kelp Egg Summoner", ["Control"])?.ToString());
    }

    // the Bomber's Die picks its burst corpse and no rosaries or shards; older kinds keep their own drops
    [Fact]
    public void Only_the_bombers_corpse_and_drops_are_copied() {
        Assert.True(Enum.TryParse<EntityType>("BayPirateBomber", out var bomber));
        Assert.True(CopiedDrops.Copies(bomber));
        Assert.False(CopiedDrops.Copies(EntityType.Mite));
        Assert.False(CopiedDrops.Copies(EntityType.MossBoneCocoon));
    }
}
