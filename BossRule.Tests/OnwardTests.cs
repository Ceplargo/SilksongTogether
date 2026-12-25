using System.IO;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class OnwardTests {
    // Dock_09's first fight: Battle Gate (2), toward right1, shut only at the fight's start, so it stayed open while the
    // fight waited for a player still on the way (round three's walk-past sweep)
    private static readonly BossOnward[] Dock09 = { new("Boss Scene/Gates/Battle Gate (2)", new[] { "left1" }) };

    [Fact]
    public void A_held_fight_shuts_what_is_onward_from_the_door_its_hero_came_in_by() =>
        Assert.Equal(new[] { "Boss Scene/Gates/Battle Gate (2)" }, Onward.Shut(Dock09, "left1"));

    // the second player's game holds the start too (the first player's copy stands in its range): its player, at the
    // same door, keeps its way in open, since only what is onward from that door is shut (the review's Critical)
    [Fact]
    public void Nothing_named_for_another_door_is_shut() => Assert.Empty(Onward.Shut(Dock09, "right1"));

    [Fact]
    public void The_Ant_Trappers_side_gate_is_onward_from_the_shaft_and_the_way_in_from_its_own_side() {
        // (0.7.2) her pit's gate to left1 stood open while she waited for the other player (walk_past, b-treach-2.log)
        var onward = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")))
            .Single(b => b.Flag == "defeatedAntTrapper").Onward!;
        Assert.Equal(new[] { "Boss Scene/Gates/Battle Gate Ant Straight (2)" }, Onward.Shut(onward, "top1"));
        Assert.Empty(Onward.Shut(onward, "left1"));
    }

    [Fact]
    public void Without_a_known_way_in_nothing_is_shut() => Assert.Empty(Onward.Shut(Dock09, null));
}
