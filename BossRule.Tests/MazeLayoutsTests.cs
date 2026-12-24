using System.Collections.Generic;
using System.Linq;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.5 World B, 5d) Dust_Maze_08's trap layout: each game drew its own picks (probe_maze_picks: the host's Level Sets
// (2) and (5), the friend's (10) and (12)); a following game takes the scene host's
public class MazeLayoutsTests {
    // (0.7.1 sounds A) MazeFollow searched every room for a controller, in every frame, till it found one
    [Fact]
    public void Only_the_Dust_Mazes_rooms_are_searched_for_a_controller() {
        foreach (var room in new[] { "Dust_Maze_01", "Dust_Maze_08", "Dust_Maze_crossing", "Dust_Maze_Last_Hall" }) Assert.True(MazeLayouts.Maze(room));
        foreach (var room in new[] { "Bone_02", "Dust_01", "Dust_Chef" }) Assert.False(MazeLayouts.Maze(room));
    }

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

    [Fact]
    public void Each_random_in_the_room_is_followed_by_its_path_and_its_childrens_places() {
        // (0.6 World B, Task 6c; probe_maze_random) the room's own Level Sets draw too: Dust_Maze_01's "Mist Maze
        // Controller/Level Set" had Break L on in the host's game and Safe (1) in the friend's; Dust_Maze_06's
        // picked "Level Set (17)" has two children named Dust Trap Spike Dropper, so a name cannot say which is on
        var word = MazeLayouts.Word([
            ("Level Set (17)", []),
            (MazeLayouts.RandomKey("Mist Maze Controller/Level Set"), ["2"]),
            (MazeLayouts.RandomKey("Level Set (17)"), ["0", "3"]),
        ]);
        var layout = MazeLayouts.Parse(word)!;
        Assert.True(MazeLayouts.Wants(layout, "Level Set (17)"));
        Assert.False(MazeLayouts.Wants(layout, "Level Set"));  // a random's key is never a pick's name
        var randoms = MazeLayouts.Randoms(layout).ToDictionary(r => r.Path, r => r.On);
        Assert.Equal(2, randoms.Count);
        Assert.Equal(new HashSet<int> { 2 }, randoms["Mist Maze Controller/Level Set"]);
        Assert.Equal(new HashSet<int> { 0, 3 }, randoms["Level Set (17)"]);
        Assert.Empty(MazeLayouts.Randoms(MazeLayouts.Parse("@Level Set=x")!).Single().On);  // a broken place is none
    }
}
