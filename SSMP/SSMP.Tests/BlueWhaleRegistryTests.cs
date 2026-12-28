using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.7.3) names and states as Bay_Island_Basement's dump has them. Her FSMs sit on the Head, two objects under the one they
// move, so each of the three is its own entity
public class BlueWhaleRegistryTests {
    // her burst's Animator was never told to play: 1.7 to 2.2 s late, 10 of 10 (NOTES 3741)
    [Theory]
    [InlineData("Blue Whale Water Burst", true)]
    [InlineData("Abyss_Cocoon_Silk", true)] // Lost Lace's phase 3: Silk hung on in the friend's game (NOTES 3746)
    [InlineData("Swamp Barnacle", false)] // others' Animators are left as they were
    public void A_named_objects_animator_plays_what_the_hosts_does(string name, bool plays) =>
        Assert.Equal(plays, CopyLooks.PlaysAnimator(name));

    // the follow set a landed boulder's splash on and off against its animation: 20 to 55 splashes for the host's 13
    [Theory]
    [InlineData("Bone_Boulder BlueWhale(Clone)", "Splash Effects", true)]
    [InlineData("Bone_Boulder BlueWhale(Clone)", "Sprites", false)] // which rock it is, and its hurt box: the host's
    [InlineData("Bone_Boulder BlueWhale Escape (2)", "Splash Effects", false)]
    [InlineData("Bone_Boulder SK (13)", "Splash Effects", false)]
    public void A_boulders_splash_is_its_own_animations(string name, string part, bool own) =>
        Assert.Equal(own, ThrownCopies.OwnPart(name, part));

    private static JsonElement Entry(JsonElement entries, string name) =>
        Assert.Single(entries.EnumerateArray().Where(e => e.GetProperty("base_object_name").GetString() == name));

    [Fact]
    public void Her_body_her_group_and_her_head_are_followed_one_under_the_other() {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var body = Entry(json.RootElement, "Blue Whale Boss");
        var group = Entry(body.GetProperty("children"), "Sorting Group");
        var head = Entry(group.GetProperty("children"), "Head");
        foreach (var part in new[] { body, group, head }) {
            Assert.Equal("BlueWhale", part.GetProperty("type").GetString());
            Assert.Contains("Rotation", part.GetProperty("components").EnumerateArray().Select(c => c.GetString()));
        }

        Assert.False(body.TryGetProperty("fsm_names", out _)); // neither has an FSM
        Assert.False(group.TryGetProperty("fsm_names", out _));
        Assert.Contains("Control", head.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("Blue Whale Boss", group.GetProperty("parent_name").GetString());
        Assert.Equal("Sorting Group", head.GetProperty("parent_name").GetString());
        Assert.True(Enum.TryParse<EntityType>("BlueWhale", out _));
    }

    [Fact]
    public void What_drops_her_boulders_is_an_entity_kind() { // each game dropped its own, on its own hero
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "entity-registry.json")));
        var entry = Entry(json.RootElement, "Boss Drop Boulders");
        Assert.Equal("BlueWhaleBoulders", entry.GetProperty("type").GetString());
        Assert.True(Enum.TryParse<EntityType>("BlueWhaleBoulders", out _));
        Assert.Equal(["Control"], entry.GetProperty("fsm_names").EnumerateArray().Select(e => e.GetString()));
    }

    // held whole, it was never held at all: her scene loads late, and only a PicksOnly picker is held again each frame
    [Fact]
    public void Her_vines_picker_is_heard_but_moves_and_grows_no_vine() {
        Assert.True(StagePicks.Senders.TryGetValue("Blue Whale Boss", out var senders));
        Assert.Equal([("Vine Sets", "Control", true)], senders);
        Assert.True(StagePicks.Holds("Grow Front", "SendEventByName", "Vine Sets"));
        Assert.True(StagePicks.Holds("Grow Back", "SetPosition2d", "Vine Sets"));
        Assert.False(StagePicks.Holds("Grow Front", "PlayAudioEvent", "Vine Sets"));
        Assert.False(StagePicks.Holds("Attack", "SendEventByName", "Flare Glitter"));
    }

    [Theory]
    [InlineData("Lifeblood Vines Parent")]
    [InlineData("Lifeblood Vines Parent (8)")]
    public void A_vine_grows_on_the_hosts_word_at_the_hosts_place(string vine) {
        Assert.Equal("Idle", OwnPauses.Waits("Pause", vine, "Control")); // its own random 0.01 to 0.5 s
        Assert.Equal("Idle", OwnPauses.Waits("Pause 2", vine, "Control"));
        Assert.Null(OwnPauses.Waits("Grow Regular", vine, "Control"));
        Assert.True(GivenStates.PlacesBefore(vine, "Control", "Grow Regular")); // its pick is drawn by its place
        Assert.True(GivenStates.PlacesBefore(vine, "Control", "Grow Alt"));
        Assert.Equal(-1f, StageFlips.ScaleX(vine, 1f, true));
    }

    [Fact]
    public void Another_objects_Pause_runs_on() {
        Assert.Null(OwnPauses.Waits("Pause", "Trapper Boss Spike (1)", "Control"));
        Assert.Null(OwnPauses.Waits("Trap Pause", "Lifeblood Vines Parent", "Control"));
        Assert.True(OwnPauses.IsPause("Pause") && OwnPauses.IsPause("Pause 2") && OwnPauses.IsPause("Trap Pause"));
        Assert.False(OwnPauses.IsPause("Idle"));
    }

    [Theory]
    [InlineData("Grow Regular")]
    [InlineData("Grow Alt")]
    public void A_vine_her_body_crushed_goes_down_on_the_way_to_rest(string grown) => // Destroy lasts one frame
        Assert.Equal("Destroy", ThroughStates.Through("Lifeblood Vines Parent (3)", "Control", grown, "Idle"));

    [Theory]
    [InlineData("BlueWhale", "Bit Animator", true)] // her mouth and tendrils: actions SSMP sends none of
    [InlineData("BlueWhale", "Effects Follow", true)] // her splashes stay under her
    [InlineData("BlueWhale", "Control", false)]
    [InlineData("BlueWhale", "Spurt Bullets", false)]
    [InlineData("BlueAngel", "Bit Animator", false)]
    public void Only_her_looks_run_on_her_copy(string type, string fsm, bool runs) =>
        Assert.Equal(runs, CopyLooks.Runs(Enum.Parse<EntityType>(type), fsm));
}
