using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Action;
using Xunit;

// (0.7.3, Sea of Sorrow) the Bay's gulls, fishers, squids, prawns, clams and woodtocks, each game's own until now
public class SeaCreatureRegistryTests {
    // the entry of the longest name an object's holds, any one of whose FSMs the object has (EntityRegistry's rule)
    private static string? TypeOf(string name, string[] fsms) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        return json.RootElement.EnumerateArray()
            .Where(e => name.Contains(e.GetProperty("base_object_name").GetString()!) &&
                        e.GetProperty("fsm_names").EnumerateArray().Any(f => fsms.Contains(f.GetString())))
            .OrderByDescending(e => e.GetProperty("base_object_name").GetString()!.Length)
            .Select(e => e.GetProperty("type").GetString()).FirstOrDefault();
    }

    [Theory]
    [InlineData("Bay Jelly Giant (2)", "Control", "BayJellyGiant")]
    [InlineData("Bay Gull Large", "Control|FSM", "BayGullLarge")]
    [InlineData("Bay Fisher Fly", "Control|FSM", "BayFisherFly")]
    [InlineData("Bay Fisher Fly", "Control", "BayFisherFly")]  // Bay_Raft's battle
    [InlineData("Bay Fisher Long (1)", "Control", "BayFisherLong")]
    [InlineData("Bay Fisher Tall", "Control", "BayFisherTall")]
    [InlineData("Bay Gull Small (4)", "Control|FSM|Glide Motion", "BayGullSmall")]
    [InlineData("Bay Gull Small Call Variant (1)", "Control|FSM|Glide Motion", "BayGullSmall")]
    [InlineData("Bay Gull Small Blue Variant", "Control|FSM|Glide Motion", "BayGullSmall")]
    [InlineData("Bay Gull Small Blue Call Variant (2)", "Control|FSM|Glide Motion", "BayGullSmall")]
    [InlineData("Bay Gull Small FlyAway", "Control|FSM|Glide Motion", "BayGullSmall")]
    [InlineData("Bay Squid", "Control|FSM|Die In Maggot Water", "BaySquid")]
    [InlineData("Bay Squid BlueBlood", "Control|Decelerate", "BaySquidBlue")]
    [InlineData("Bay Prawn (1)", "Control|Water Control|Seafarer Control|Follow Surface", "BayPrawn")]
    [InlineData("Bay Prawn Kelp (2)", "Control|Water Control|Seafarer Control|Follow Surface", "BayPrawn")]
    [InlineData("Clam Goomba", "Control|Detect Grab|Snap Voice", "ClamGoomba")]
    [InlineData("Clam Air (3)", "Behaviour", "ClamAir")]
    [InlineData("Clam Ground", "Behaviour", "ClamGround")]
    [InlineData("Woodtock Adult", "Behaviour", "Woodtock")]
    [InlineData("Woodtock Child (2)", "Behaviour", "Woodtock")]
    public void Each_sea_creature_is_an_entity(string name, string fsms, string type) {
        Assert.Equal(type, TypeOf(name, fsms.Split('|')));
        Assert.True(Enum.TryParse<EntityType>(type, out _));
    }

    // scenery and a thrown thing, whose names hold a creature's. The fisher's projectile does match by its
    // Control, harmlessly: from the pool, of a type no game spawns, it stays a plain throw (EntityManager.OnGameObjectSpawned)
    [Theory]
    [InlineData("Bay Gull Small Caged", "Control")]
    [InlineData("Bay Gull BG (3)", "Control|Glide Motion")]
    [InlineData("Bay Gull Smeebug Variant", "Control|Appearance")]
    [InlineData("Bay Squid Ink Beam(Clone)", "Control")]
    [InlineData("Clam Goomba Bomb Effects", "Control")]
    [InlineData("Crust Wall Clam Tall", "Control")]
    public void What_only_shares_a_creatures_name_is_none(string name, string fsms) =>
        Assert.Null(TypeOf(name, fsms.Split('|')));

    /// <summary>A Clam Goomba drops its two pearls only once its script has set them.</summary>
    [Fact]
    public void A_clam_goombas_pearls_go_to_its_copy() => Assert.True(CopiedDrops.Copies(EntityType.ClamGoomba));
}
