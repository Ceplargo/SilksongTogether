using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

// (0.3.21) The game saves some objects under the scene GLOBAL_SHARED, whichever room they stand in: Bone_10's Caravan
// Lech (Found persistent bool in scene: (Caravan Lech, GLOBAL_SHARED)). save-data.json had it only under its rooms'
// names, so a talk with it was never sent ("Not in persistent bool save data values"): True for the talker, False for
// the friend, and None for the friend after a save and rejoin (the world sweep, c-wsweep-host-p3-1.log).
public class SaveDataFileTests {
    [Fact]
    public void The_caravan_lech_is_synced_under_the_scene_the_game_saves_it_in() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        var item = Assert.Single(json.RootElement.GetProperty("persistentBoolItems").EnumerateArray().Where(e =>
            e.GetProperty("Key").GetProperty("id").GetString() == "Caravan Lech" &&
            e.GetProperty("Key").GetProperty("sceneName").GetString() == "GLOBAL_SHARED"));
        Assert.True(item.GetProperty("Value").GetProperty("Sync").GetBoolean());
        Assert.True(item.GetProperty("Value").GetProperty("IgnoreSceneHost").GetBoolean());
    }

    // (0.3.22 save checks Task 9 C) Bone_East_10_Church's lever saves under its id and scene swapped (Found persistent
    // bool: Bone_East_10_Church, Song_lever_side): never sent, False in the other game, and lost over a bench save and
    // rejoin with SSMP on (the host's too, the friend elsewhere) while the game alone kept it (game_alone_trip)
    [Fact]
    public void The_church_lever_is_synced_under_the_key_the_game_saves_it_with() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        var item = Assert.Single(json.RootElement.GetProperty("persistentBoolItems").EnumerateArray().Where(e =>
            e.GetProperty("Key").GetProperty("id").GetString() == "Bone_East_10_Church" &&
            e.GetProperty("Key").GetProperty("sceneName").GetString() == "Song_lever_side"));
        Assert.True(item.GetProperty("Value").GetProperty("Sync").GetBoolean());
        Assert.True(item.GetProperty("Value").GetProperty("IgnoreSceneHost").GetBoolean());
    }

    // (0.3.22, from the original SSMP's 4d7ca26) The game keeps these six as ulong bit masks (PlayerData's only ulong
    // fields); labelled System.Int32, a value's top 32 bits were cut off on decode and set into a ulong field
    [Theory]
    [InlineData("memoryOrbs_Clover_18_A")]
    [InlineData("memoryOrbs_Clover_18_B")]
    [InlineData("memoryOrbs_Clover_18_C")]
    [InlineData("memoryOrbs_Clover_18_D")]
    [InlineData("memoryOrbs_Clover_18_E")]
    [InlineData("memoryOrbs_Clover_19")]
    public void The_clover_memory_orbs_are_ulong(string name) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        Assert.Equal("System.UInt64",
            json.RootElement.GetProperty("playerData").GetProperty(name).GetProperty("VarType").GetString());
    }

    // (0.4.1) The game saves these breakables under ids save-data.json lacked: 0.3.23's scan of the final build's bench
    // save pass found them (Found persistent bool in scene) beside no entry (NOTES 490), so a break was never sent
    // ("Not in persistent bool save data") nor kept for the other player. Bone_East_03's grave marker had its entry.
    [Theory]
    [InlineData("grave_marker_break_grey", "Bone_09")]
    [InlineData("grave_marker_break_grey", "Shellwood_11")]
    [InlineData("grave_marker_break_grey (2)", "Bonegrave")]
    [InlineData("grave_marker_break_grey (2)", "Shellgrave")]
    [InlineData("Toll Door Breakable Cog", "Bone_East_10_Room")]
    public void The_saved_breakables_are_synced(string id, string scene) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        var item = Assert.Single(json.RootElement.GetProperty("persistentBoolItems").EnumerateArray().Where(e =>
            e.GetProperty("Key").GetProperty("id").GetString() == id &&
            e.GetProperty("Key").GetProperty("sceneName").GetString() == scene));
        Assert.True(item.GetProperty("Value").GetProperty("Sync").GetBoolean());
        Assert.True(item.GetProperty("Value").GetProperty("IgnoreSceneHost").GetBoolean());
    }

    // (0.6 world A) Act 3's: Bellway_01's wall and Dust_02's gate (Not in persistent bool save data values: None for
    // the friend after a bench save, quit and rejoin; 196-o2, o4 and pair 3's probe, NOTES 1035). Listed in
    // laterBoolItems, numbered after every other key, so each 0.5.1 key keeps its number (NOTES 1037)
    [Theory]
    [InlineData("Act3_Bellway_01_Breakable_wall", "Bellway_01")]
    [InlineData("Dust_02Gate", "Dust_02")]
    public void The_act3_saves_are_synced_and_numbered_last(string id, string scene) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        bool Is(JsonElement e) => e.GetProperty("Key").GetProperty("id").GetString() == id &&
                                  e.GetProperty("Key").GetProperty("sceneName").GetString() == scene;
        Assert.DoesNotContain(json.RootElement.GetProperty("persistentBoolItems").EnumerateArray(), Is);
        var item = Assert.Single(json.RootElement.GetProperty("laterBoolItems").EnumerateArray().Where(Is));
        Assert.True(item.GetProperty("Value").GetProperty("Sync").GetBoolean());
        Assert.True(item.GetProperty("Value").GetProperty("IgnoreSceneHost").GetBoolean());
    }

    // (0.6 world A) Act 3's caravan troupe saves under Aqueduct_05 (its own scene Aqueduct_05_caravan, which
    // save-data.json listed it under): the leader's talk a bool, the tall member's an int, numbered last (NOTES 1203)
    [Theory]
    [InlineData("laterBoolItems", "Caravan Troupe Leader Fleatopia NPC", "System.Boolean")]
    [InlineData("laterIntItems", "Caravan Troup Member Tall - Act 3", "System.Int32")]
    public void The_act3_caravan_troupe_is_synced_under_aqueduct_05(string section, string id, string type) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        var item = Assert.Single(json.RootElement.GetProperty(section).EnumerateArray().Where(e =>
            e.GetProperty("Key").GetProperty("id").GetString() == id &&
            e.GetProperty("Key").GetProperty("sceneName").GetString() == "Aqueduct_05"));
        Assert.True(item.GetProperty("Value").GetProperty("Sync").GetBoolean());
        Assert.Equal(type, item.GetProperty("Value").GetProperty("VarType").GetString());
    }

    // (0.5) Library_04's One Way Wall saves as Top Shortcut (Found persistent bool in scene: (Top Shortcut,
    // Library_04)); save-data.json listed it as One Way Wall, an id nothing in Library_04 saves as. So an opened
    // wall was never sent ("Not in persistent bool save data values") and the friend's game lost it at a bench
    // save, quit and rejoin (World B's Act 2 bench pass, all four orders: None for the friend, was True)
    [Fact]
    public void The_library_one_way_wall_is_synced_under_the_id_the_game_saves_it_as() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "save-data.json")));
        var item = Assert.Single(json.RootElement.GetProperty("persistentBoolItems").EnumerateArray().Where(e =>
            e.GetProperty("Key").GetProperty("id").GetString() == "Top Shortcut" &&
            e.GetProperty("Key").GetProperty("sceneName").GetString() == "Library_04"));
        Assert.True(item.GetProperty("Value").GetProperty("Sync").GetBoolean());
        Assert.True(item.GetProperty("Value").GetProperty("IgnoreSceneHost").GetBoolean());
    }
}
