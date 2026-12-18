using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

/// <summary>(NOTES 2156) The scene host marks a box's on that a sent replay brought; the copy waits only on a marked on.</summary>
public class DamageMarkTests {
    // Bone Hunter's Body Damager, Moorwing's Idle Hurtbox: the game's own reset on a state's exit turns them on, no
    // replay is sent for it, and the copy waited 0.2 s for nothing (90 fallback lines, run 171927)
    [Fact]
    public void An_unmarked_on_never_waits() {
        foreach (var waited in new[] { 0f, 0.1f, 0.19f, 0.27f, 0.5f }) {
            Assert.Equal(SwitchOnWait.Act.Apply, SwitchOnWait.DecideFor(on: true, marked: false, copyOn: false, waited));
        }
    }

    // the Blade Spider's Blades: a replay the scene host sent turned them on, so the copy waits for it
    [Fact]
    public void A_marked_on_waits_for_its_replay() {
        Assert.Equal(SwitchOnWait.Act.Wait, SwitchOnWait.DecideFor(on: true, marked: true, copyOn: false, 0f));
        Assert.Equal(SwitchOnWait.Act.Wait, SwitchOnWait.DecideFor(on: true, marked: true, copyOn: false, 0.14f));
        Assert.Equal(SwitchOnWait.Act.Fallback, SwitchOnWait.DecideFor(on: true, marked: true, copyOn: false, 0.15f));
    }

    // (sweep A) the Song Knight's WindSlash Hit: no switch-on in the copy's game resolves to it, so no replay can show it
    [Fact]
    public void A_marked_on_waits_only_for_a_replay_this_game_can_apply() {
        Assert.True(SwitchOnWait.MarkHolds(marked: true, replayable: true));
        Assert.False(SwitchOnWait.MarkHolds(marked: true, replayable: false));
        Assert.False(SwitchOnWait.MarkHolds(marked: false, replayable: true));
    }

    [Fact]
    public void The_never_shown_line_names_the_box_and_its_swing() {
        var line = SwitchOnWait.NeverShownLine("Song Knight(Clone)/WindSlash Hit", "Song Knight(Clone)", 0.079f, "", 7563);
        Assert.StartsWith("(coop) damager on never shown: Song Knight(Clone)/WindSlash Hit of Song Knight(Clone)", line);
        Assert.Contains("its on ended by an off after 0.079 s", line);
        Assert.Contains("frame 7563", line);
    }

    // the cap: a marked on whose replay never came (lost twice) is a fault, its line names the replayed actions
    [Fact]
    public void The_caps_line_names_the_replayed_actions() {
        var line = SwitchOnWait.FaultLine("Fly Tinker", "Coral Conch Driller Giant Solo(Clone)", 0.5f,
            "Control/Shoot Emerge Control/Roar Emerge", "Control/Shoot Emerge", 113019);
        Assert.Contains("damager on not carried by a replay", line);
        Assert.Contains("Fly Tinker of Coral Conch Driller Giant Solo(Clone)", line);
        Assert.Contains("replayed by Control/Shoot Emerge Control/Roar Emerge", line);
        Assert.Contains("after 0.500 s", line);
    }

    // only a new on in a poll where a sent replay switched the box
    [Fact]
    public void The_scene_host_marks_only_a_new_on_a_sent_replay_brought() {
        Assert.True(SwitchOnWait.Marks(wasOn: false, on: true, replayed: true));
        Assert.False(SwitchOnWait.Marks(wasOn: false, on: true, replayed: false));
        Assert.False(SwitchOnWait.Marks(wasOn: true, on: true, replayed: true));
        Assert.False(SwitchOnWait.Marks(wasOn: false, on: false, replayed: true));
    }

    [Fact]
    public void A_box_and_its_mark_survive_the_wire() {
        // every field back as sent, the mark too, with and without the thunk's place
        foreach (var carried in new[] { true, false }) {
            var sent = new DamageBox {
                Dealt = 2, Active = true, Enabled = true, OnCount = 7, Thunks = 3, Placed = true, ThunkX = 1.5f,
                ThunkY = -4.25f, Carried = carried
            };
            var bytes = new System.Collections.Generic.List<byte>();
            DamageBoxWire.Write(bytes.Add, sent);
            DamageBoxWire.Write(bytes.Add, sent with { Placed = false, Carried = !carried });
            var at = 0;
            byte Next() => bytes[at++];
            var read = (System.Func<byte>) Next;
            Assert.Equal(sent, DamageBoxWire.Read(read));
            Assert.Equal(sent with { Placed = false, ThunkX = 0f, ThunkY = 0f, Carried = !carried }, DamageBoxWire.Read(read));
            Assert.Equal(bytes.Count, at);
        }
    }
}
