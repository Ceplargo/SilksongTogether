using System.Collections.Generic;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.5 World B, 5d) Dust_Maze_08's trap layout: each game drew its own picks (probe_maze_picks: the host's Level Sets
// (2) and (5), the friend's (10) and (12)); a following game takes the scene host's
public class MazeLayoutsTests {
    [Fact]
    public void A_layout_word_reads_back_as_the_scene_hosts_picks() {
        var word = MazeLayouts.Word([
            ("Level Set (5)", ["Dust Trap Spike Plate"]),
            ("Level Set (2)", []),
            ("Dust Trap Spike Dropper", []),
        ]);
        var layout = MazeLayouts.Parse(word)!;
        Assert.Equal(3, layout.Count);
        Assert.True(MazeLayouts.Wants(layout, "Level Set (5)"));
        Assert.True(MazeLayouts.Wants(layout, "Dust Trap Spike Dropper"));
        Assert.False(MazeLayouts.Wants(layout, "Level Set (10)"));
        Assert.True(MazeLayouts.WantsTrap(layout, "Level Set (5)", "Dust Trap Spike Plate"));
        Assert.False(MazeLayouts.WantsTrap(layout, "Level Set (5)", "Dust Trap Spike Dropper"));
        Assert.False(MazeLayouts.WantsTrap(layout, "Level Set (2)", "Dust Trap Spike Plate"));
        Assert.False(MazeLayouts.WantsTrap(layout, "Level Set (10)", "Dust Trap Spike Dropper"));
    }

    [Fact]
    public void A_scene_host_with_no_picks_turns_every_set_off() {
        var layout = MazeLayouts.Parse(MazeLayouts.Word(new List<(string, IEnumerable<string>)>()))!;
        Assert.Empty(layout);
        Assert.False(MazeLayouts.Wants(layout, "Level Set (2)"));
    }

    [Fact]
    public void An_ask_or_a_broken_word_is_no_layout() {
        Assert.Null(MazeLayouts.Parse(MazeLayouts.Ask));
        Assert.Null(MazeLayouts.Parse("Level Set (2)"));
        Assert.Null(MazeLayouts.Parse("=Dust Trap Spike Plate"));
        Assert.NotNull(MazeLayouts.Parse("Level Set (2)="));  // the same set, well formed
    }

    [Fact]
    public void The_layout_is_read_once_the_controller_is_past_its_picks() {
        Assert.False(MazeLayouts.PicksDone("Init"));
        Assert.False(MazeLayouts.PicksDone("Set Traps"));
        Assert.False(MazeLayouts.PicksDone("Get Trap Count"));
        Assert.False(MazeLayouts.PicksDone(null));
        Assert.True(MazeLayouts.PicksDone("Get Wraith Count"));
        Assert.True(MazeLayouts.PicksDone("Music Lv1"));
        Assert.True(MazeLayouts.PicksDone("Tension"));
    }

    [Fact]
    public void Mite_traps_are_SSMPs_and_only_level_sets_carry_traps() {
        Assert.True(MazeLayouts.Kept("Mite Trap"));
        Assert.True(MazeLayouts.Kept("Mite Trap(Clone)"));
        Assert.False(MazeLayouts.Kept("Dust Trap Spike Dropper"));
        Assert.True(MazeLayouts.IsSet("Level Set (12)"));
        Assert.False(MazeLayouts.IsSet("Dust Trap Spike Dropper"));
    }
}
