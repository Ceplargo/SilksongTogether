using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.7.3) names and states as Bay_Cave_10's dump has them. No entry: each game ran its own Blue Angel, asleep in the game
// that had not started her, and 51 of the host's 58 heatseekers never showed for the friend (NOTES 3540)
public class BlueAngelRegistryTests {
    [Theory]
    [InlineData("Blue Angel", "BlueAngel", new[] { "Control", "Ambient Heatseekers", "Stun Control" })]
    [InlineData("Blue Angel Bubble", "BlueAngelBubble", new[] { "Zero HP" })] // its own health, beside her in Boss Scene
    public void She_and_her_bubble_are_entity_kinds(string name, string type, string[] fsms) {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Assert.Single(json.RootElement.EnumerateArray()
            .Where(e => e.GetProperty("base_object_name").GetString() == name));
        Assert.Equal(type, entry.GetProperty("type").GetString());
        Assert.True(Enum.TryParse<EntityType>(type, out _));
        Assert.Equal(fsms, entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public void The_picker_of_her_shots_is_held_whole_and_her_platforms_but_for_its_word() {
        Assert.True(StagePicks.Senders.TryGetValue("Blue Angel", out var senders));
        Assert.Equal([("RapidShot Control", "Control", false), ("Drop Plat Control", "Control", true)], senders);
    }

    // held whole, it never shook the friend's screen before the floor drops (once in each of the 4 logs, NOTES 3741)
    [Theory]
    [InlineData("Drop Plat Control", "DROP", true)]
    [InlineData("Drop Plat Control", "SINK", true)]
    [InlineData("Drop Plat Control", "LIFT", true)]
    [InlineData("Drop Plat Control", "LEFT", false)] // to itself: where its last pick stood
    [InlineData("Flare Glitter", "DROP", false)]
    public void Her_platforms_picker_shakes_and_waits_but_tells_no_platform(string picker, string word, bool mute) {
        Assert.Equal(mute, StagePicks.Mutes(picker, word));
        Assert.False(StagePicks.Holds("Drop Choice", "DoCameraShake", "Drop Plat Control"));
    }

    // Set Plats, one frame, says which of its two platforms falls: no update names it, and the copy's fell, rose and broke
    // with none (its rise 0.2 s early, no break heard)
    [Theory]
    [InlineData("Drop Antic", true, "Platform A")]
    [InlineData("Drop Antic & Sink", false, "Platform B")]
    [InlineData("Drop", true, null)] // its own Drop has turned Drop A Next over
    [InlineData("Lift Antic", true, null)]
    public void A_platform_about_to_drop_is_picked_as_its_own_step_would(string to, bool aNext, string? platform) {
        Assert.Equal(platform, DropPlats.Falling("Drop Plat B", "Control", to, aNext));
        Assert.Null(DropPlats.Falling("Drop Plat B", "Set Hazard Respawn", to, aNext));
        Assert.Null(DropPlats.Falling("Trapper Barb Trap", "Control", to, aNext));
    }

    [Theory]
    [InlineData("Drop", "Splash", "Break Prev")]
    [InlineData("Splash", "Inactive", "Break")]
    [InlineData("Lift", "Inactive", "Lift Break")]
    [InlineData("Splash Away", "Inactive", null)] // sunk, not broken
    public void A_platform_breaks_in_every_game(string from, string to, string? through) =>
        Assert.Equal(through, ThroughStates.Through("Drop Plat C", "Control", from, to));
}
