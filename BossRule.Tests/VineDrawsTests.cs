using System.Linq;
using Xunit;

namespace BossRule.Tests;

// (0.7.3) Bay_Island_Basement's vines: names from its dump
public class VineDrawsTests {
    [Fact]
    public void A_vine_parent_picks_the_same_vine_in_every_game() {
        for (var i = 0; i < 60; i++) {
            var x = 280f + i;
            var pick = VineDraws.Pick("Lifeblood Vines Parent (4)", x, 5);
            Assert.InRange(pick!.Value, 0, 4);
            Assert.Equal(pick, VineDraws.Pick("Lifeblood Vines Parent (4)", x + 0.00003f, 5)); // the place as another game has it
        }
    }

    [Fact]
    public void Its_picks_vary_as_the_games_do() =>
        Assert.Equal(5, Enumerable.Range(0, 60).Select(i => VineDraws.Pick("Lifeblood Vines Parent", 280f + i, 5)).Distinct().Count());

    [Fact]
    public void Anything_else_keeps_the_games_own_draw() {
        Assert.Null(VineDraws.Pick("Vine Sets", 280f, 5));
        Assert.Null(VineDraws.Pick("Lifeblood Vines Parent", 280f, 0)); // no vine there
    }

    [Fact]
    public void Her_mouth_is_told_the_attack_of_her_phase() {
        Assert.Equal("CAST", VineDraws.CastEvent("Idle Tendril", ""));
        Assert.Equal("CAST WHITE", VineDraws.CastEvent("Cast W Tendril", "CAST")); // her second phase opens with one
        Assert.Equal("CAST WHITE", VineDraws.CastEvent("Roar Tendril", "CAST WHITE")); // and lasts
    }

    [Fact]
    public void Her_tendrils_show_all_four_clips_in_each_state_and_another_one_in_the_next() {
        string[] tendrils = ["Blue Whale Tendril", .. Enumerable.Range(1, 15).Select(i => $"Blue Whale Tendril ({i})")];
        string[] states = ["Idle Tendril", "Roar Tendril", "Cast Tendril", "Cast W Tendril"];
        foreach (var state in states) {
            Assert.Equal([0, 1, 2, 3], tendrils.Select(t => VineDraws.Clip(t, state, 4)!.Value).Distinct().Order());
        }

        Assert.Contains(tendrils, t => states.Select(s => VineDraws.Clip(t, s, 4)).Distinct().Count() > 2);
        Assert.Null(VineDraws.Clip("Blue Whale Inner Blob (1)", "Idle Tendril", 4)); // the game's own draw
        Assert.Null(VineDraws.Clip("Blue Whale Tendril", "Idle Tendril", 0));
    }
}
