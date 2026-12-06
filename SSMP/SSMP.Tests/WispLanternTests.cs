using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using Xunit;

public class WispLanternTests {
    private static JsonDocument Registry(string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)));

    // (0.6 enemies A, NOTES 1233) the Wisp Flame Lanterns were no entity, so each game ran its own: each woke and fired
    // its own fireball, which dove at its own game's hero (Wisp_08: the explosions 18 to 20 units apart)
    [Fact]
    public void The_wisp_lanterns_are_an_entity_kind() {
        using var json = Registry("entity-registry.json");
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == "Wisp Flame Lantern"));
        Assert.Equal(EntityType.WispFlameLantern, Enum.Parse<EntityType>(entry.GetProperty("type").GetString()!));
        Assert.Contains("Control", entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }

    // the fireball's Fire and Fire Start chase with ChaseObjectWisp, whose target only a targeted action type takes
    [Fact]
    public void The_fireballs_chase_is_a_targeted_action() {
        using var json = Registry("action-registry.json");
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("type").GetString() == "ChaseObjectWisp"));
        Assert.True(entry.TryGetProperty("targeted_fsm", out var targeted) && targeted.GetBoolean());
    }

    [Fact]
    public void Only_a_lanterns_shot_aims_at_the_nearest_player() {
        Assert.True(LanternAims.AimsAtNearest("Wisp Flame Lantern"));
        Assert.True(LanternAims.AimsAtNearest("Wisp Flame Lantern (2)"));
        // the Father of the Flame's fireballs (the same Wisp Fireball) and the wisps keep their own aim
        Assert.False(LanternAims.AimsAtNearest("Wisp Pyre Effigy"));
        Assert.False(LanternAims.AimsAtNearest("Farmer Wisp Immolater Variant"));
    }

    // (probe_wisp_lanterns, 2026-12-05) the friend's break of its copy saved as "Wisp Flame Lantern(Clone)", never sent,
    // so the host's lantern kept firing; the host's break went to the friend's hidden original, so its copy stayed whole
    [Fact]
    public void A_lanterns_copy_saves_and_takes_its_lanterns_break() {
        Assert.True(LanternBreaks.KeepsId("Wisp Flame Lantern"));
        Assert.True(LanternBreaks.KeepsId("Wisp Flame Lantern (1)"));
        Assert.True(LanternBreaks.BreaksCopy("Wisp Flame Lantern(Clone)"));
        Assert.True(LanternBreaks.BreaksCopy("Wisp Flame Lantern (2)(Clone)"));
        // the scene host's own lantern breaks by its FSM, as before (ArrivedBreaks); other copies keep their own rules
        Assert.False(LanternBreaks.BreaksCopy("Wisp Flame Lantern (1)"));
        Assert.False(LanternBreaks.BreaksCopy("Song Creeper (1)(Clone)"));
        Assert.False(LanternBreaks.KeepsId("Song Creeper (1)"));
    }
}
