using System;
using SSMP.Game.Client.Entity;
using Xunit;

public class EntitySpawnRulesTests {
    [Theory]
    [InlineData("GrassBall", "Grass Ball")]
    [InlineData("WoodWasp", "Shellwood Wasp")]
    [InlineData("ShellwoodHive", null)]
    [InlineData("MossBoneCocoon", null)]
    public void Only_supported_spawn_types_choose_their_native_prefab(string type, string? expected) =>
        Assert.Equal(expected, EntitySpawnRules.PrefabName(Enum.Parse<EntityType>(type)));

    [Theory]
    [InlineData("WoodWasp", false, true)]
    [InlineData("WoodWasp", true, false)]
    [InlineData("GrassBall", false, false)]
    [InlineData("ShellwoodHive", false, false)]
    public void Only_early_created_wasps_wait_for_the_room_role(string type, bool known, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.WaitsForSceneRole(Enum.Parse<EntityType>(type), known));

    [Fact]
    public void Unknown_wire_type_cannot_spawn_an_arbitrary_prefab() =>
        Assert.Null(EntitySpawnRules.PrefabName((EntityType)ushort.MaxValue));

    // (0.6 enemies A) Library_06's Scrollkeeper buddy: missing whole in the friend's game
    [Fact]
    public void A_scrollkeepers_buddy_is_a_lightbearer_spawn() =>
        Assert.Equal("Lightbearer", EntitySpawnRules.PrefabName(EntityType.Lampbearer));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void An_early_buddy_waits_for_the_room_role(bool known, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.WaitsForSceneRole(EntityType.Lampbearer, known));

    [Theory]
    [InlineData("Lampbearer", "Lightbearer(Clone)", true)]
    [InlineData("Lampbearer", "Lightbearer Globe Projectile(Clone)", false)]
    [InlineData("Lampbearer", "Lightbearer Globe Projectile", false)]
    [InlineData("WoodWasp", "Shellwood Wasp(Clone)", true)]
    public void Only_the_buddy_itself_goes_as_a_lightbearer_spawn(string type, string name, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.SpawnsObject(Enum.Parse<EntityType>(type), name));

    // (0.7.3 network) Dust_Maze_08: the maze itself makes the Mist's Wraiths, each game its own number (NOTES 3576)
    [Fact]
    public void TheMistsWraithsAreTheScenesHosts() {
        Assert.Equal("Wraith", EntitySpawnRules.PrefabName(EntityType.Wraith));
        Assert.True(EntitySpawnRules.WaitsForSceneRole(EntityType.Wraith, false));
        Assert.False(EntitySpawnRules.WaitsForSceneRole(EntityType.Wraith, true));
        Assert.True(EntitySpawnRules.Instantiates(EntityType.Wraith));
        Assert.True(EntitySpawnRules.SpawnsObject(EntityType.Wraith, "Wraith(Clone)"));
        Assert.False(EntitySpawnRules.SpawnsObject(EntityType.Wraith, "Wraith"));
        Assert.True(EntitySpawnRules.MadeByRoom(EntityType.Wraith));
        Assert.False(EntitySpawnRules.MadeByRoom(EntityType.Clawmaiden));
    }

    // (0.7.3 network) Hang_02: each game had its own three of the Maestro's Tinies, the first in three more (NOTES 3624)
    [Fact]
    public void A_maestros_tinies_are_the_scenes_hosts() {
        Assert.Equal("Song Automaton Tiny", EntitySpawnRules.PrefabName(EntityType.SongAutomatonTiny));
        Assert.True(EntitySpawnRules.WaitsForSceneRole(EntityType.SongAutomatonTiny, false));
        Assert.False(EntitySpawnRules.WaitsForSceneRole(EntityType.SongAutomatonTiny, true));
        Assert.True(EntitySpawnRules.Instantiates(EntityType.SongAutomatonTiny));
        Assert.True(EntitySpawnRules.OnlyRunnerMakes("Song Automaton Tiny"));
        Assert.False(EntitySpawnRules.OnlyRunnerMakes("Song Handmaiden"));
        Assert.False(EntitySpawnRules.OnlyRunnerMakes(null));
    }

    // (0.7.1 hits) Song_03's called Song Handmaiden: missing in the game of a player who came in after she was made
    [Fact]
    public void A_called_handmaiden_is_a_song_handmaiden_spawn_held_for_the_room_role() {
        Assert.Equal("Song Handmaiden", EntitySpawnRules.PrefabName(EntityType.Clawmaiden));
        Assert.True(EntitySpawnRules.WaitsForSceneRole(EntityType.Clawmaiden, false));
        Assert.False(EntitySpawnRules.WaitsForSceneRole(EntityType.Clawmaiden, true));
        Assert.True(EntitySpawnRules.Instantiates(EntityType.Clawmaiden));
    }

    // (0.7.1 looks) Abyss_05's cocoons make their Gloomflies switched off: hatched, one was in the runner's game alone
    [Fact]
    public void A_cocoons_gloomfly_is_a_spawn_the_other_games_build() {
        Assert.Equal("Gloomfly", EntitySpawnRules.PrefabName(EntityType.Gloomsac));
        Assert.True(EntitySpawnRules.WaitsForSceneRole(EntityType.Gloomsac, false));
        Assert.False(EntitySpawnRules.WaitsForSceneRole(EntityType.Gloomsac, true));
        Assert.True(EntitySpawnRules.Instantiates(EntityType.Gloomsac));
        Assert.True(EntitySpawnRules.SpawnsObject(EntityType.Gloomsac, "Gloomfly(Clone)", "Gloomfly Cocoon L"));
        Assert.False(EntitySpawnRules.SpawnsObject(EntityType.Gloomsac, "Gloomfly Cocoon L(Clone)", "Gloomfly Cocoon L"));
        // Abyss_02b's Gloom Beasts make theirs to wait in a folder: as spawns, all eight were out as the room loaded
        Assert.False(EntitySpawnRules.SpawnsObject(EntityType.Gloomsac, "Gloomfly(Clone)", "Gloom Beast (1)"));
    }

    // (0.7.2) Abyss_02b's Gloom Beasts: a fly goes as the Beast's Hatch lets it out, not as the room makes it
    [Theory]
    [InlineData("GargantGloom", "Hatch 1", "HATCH", true)]
    [InlineData("GargantGloom", "Hatch 2", "HATCH", true)]
    [InlineData("GargantGloom", "Hatch 1", "FINISHED", false)]
    [InlineData("GargantGloom", "Spawn Gloomflies", "", false)]
    [InlineData("Gloomsac", "Break", "HATCH", false)]
    public void A_beasts_hatch_lets_a_gloomfly_out(string type, string state, string word, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.LetsFlyOut(Enum.Parse<EntityType>(type), state, word));

    [Theory]
    [InlineData("Gloomfly(Clone)", true)]
    [InlineData("Gloomfly Cocoon L(Clone)", false)]
    public void A_let_out_gloomfly_is_a_spawn_whoever_made_it(string name, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.SpawnsObject(EntityType.Gloomsac, name, "Gloom Beast (1)", true));

    // the game keeps four flies a Beast, in its folder or out: a takeover's Beast had none and never hatched again
    [Theory]
    [InlineData(0, 4)]
    [InlineData(2, 2)]
    [InlineData(4, 0)]
    [InlineData(5, 0)]
    public void A_beast_keeps_four_flies_waiting_and_out(int flying, int waiting) =>
        Assert.Equal(waiting, EntitySpawnRules.WaitingFlies(flying));

    [Theory]
    [InlineData("GargantGloom", "Attack Choice", true)]
    [InlineData("GargantGloom", "Hatch 1", false)]
    [InlineData("Gloomsac", "Attack Choice", false)]
    public void A_beast_counts_its_flies_as_it_chooses_its_attack(string type, string state, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.CountsFlies(Enum.Parse<EntityType>(type), state));

    [Theory]
    [InlineData("Follow", false, true)]
    [InlineData("Unalert Fly", false, true)]
    [InlineData("Follow", true, false)]
    [InlineData("End", false, false)]   // a dead one's original after a takeover: its health was never told
    [InlineData("Leave", false, false)]
    public void A_dead_or_gone_fly_is_not_out(string state, bool dead, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.FlyIsOut(state, dead));

    [Theory]
    [InlineData("Gloomsac", "Hatch Out", true)]  // registered in mid-throw: off and on, it would start over
    [InlineData("Gloomsac", "", false)]          // a cocoon's, made switched off, and the other games' new one
    [InlineData("GargantGloom", "Hatch Out", false)]
    public void Only_a_fly_being_let_out_is_registered_running(string type, string state, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.RegistersRunning(Enum.Parse<EntityType>(type), state));

    [Theory]
    [InlineData("Song Handmaiden(Clone)", true)]
    [InlineData("Song Handmaiden SpriteCache(Clone)", false)]
    public void Only_the_handmaiden_herself_goes_as_her_spawn(string name, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.SpawnsObject(EntityType.Clawmaiden, name));

    [Theory]
    [InlineData("WoodWasp", true)]
    [InlineData("Lampbearer", true)]
    [InlineData("GrassBall", false)]
    public void Created_spawns_are_instantiated_and_pooled_ones_spawned(string type, bool expected) =>
        Assert.Equal(expected, EntitySpawnRules.Instantiates(Enum.Parse<EntityType>(type)));
}
