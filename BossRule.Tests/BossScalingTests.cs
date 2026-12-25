using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class BossScalingTests {
    [Theory]
    [InlineData(1, 50, 0, 1.0f)]
    [InlineData(2, 50, 0, 1.5f)]
    [InlineData(4, 50, 0, 2.5f)]
    [InlineData(3, 30, 0, 1.6f)]
    [InlineData(3, 50, 200, 2.0f)]
    public void Multiplier_follows_players_or_the_fixed_value(int players, int perPlayer, int fixedPct, float expected) =>
        Assert.Equal(expected, BossScaling.Multiplier(players, perPlayer, fixedPct), 3);

    [Fact]
    public void Health_and_switch_points_scale_together() {
        Assert.Equal(2000, BossScaling.ScaleHp(1000, 2f));
        Assert.Equal(1000f, BossScaling.ScaleThreshold(500f, 2f));
    }

    [Fact]
    public void Multiplier_never_drops_below_a_tenth() =>
        Assert.Equal(0.1f, BossScaling.Multiplier(2, -500, 0), 3);

    [Fact]
    public void Health_rounds_to_the_nearest_whole_number_and_stays_above_zero() {
        Assert.Equal(371, BossScaling.ScaleHp(247, 1.5f));
        Assert.Equal(1, BossScaling.ScaleHp(3, 0.1f));
    }

    // (0.7.2) An Act 3 save's void-taken boss (the game's BlackThreadState): the game multiplies its health by 2, or by
    // its own number (Garmond's 1), as it loads; the players' share goes on top. The Skull King, base 450: 900 for one
    // player, 1350 for two (it was 675)
    [Theory]
    [InlineData(450, false, false, 4f, 1, 450)]
    [InlineData(450, false, false, 4f, 2, 675)]
    [InlineData(450, false, false, 4f, 3, 900)]
    [InlineData(450, false, true, 4f, 2, 675)] // not void-taken: its own number does not count
    [InlineData(450, true, false, 4f, 1, 900)]
    [InlineData(450, true, false, 4f, 2, 1350)]
    [InlineData(450, true, false, 4f, 3, 1800)]
    [InlineData(20, true, true, 4f, 1, 80)]
    [InlineData(20, true, true, 4f, 2, 120)]
    [InlineData(20, true, true, 4f, 3, 160)]
    [InlineData(900, true, true, 1f, 2, 1350)] // Garmond: void-taken, his number 1
    public void A_void_taken_body_keeps_the_games_own_multiplier(int baseHp, bool threaded, bool useCustom, float custom,
        int players, int expected) =>
        Assert.Equal(expected, BossScaling.BodyHp(baseHp, BossScaling.Multiplier(players, 50, 0),
            BossScaling.ThreadedMultiplier(threaded, useCustom, custom)));

    // As the game floors its own product (BlackThreadState.SetupThreaded): 15 x 2.5 is 37, then the players' share
    [Fact]
    public void The_games_own_product_is_floored_as_the_game_does() =>
        Assert.Equal(56, BossScaling.BodyHp(15, 1.5f, 2.5f));

    // (0.7.2) A void-taken boss's switch point follows the health its FSM read it from: the Savage Beastfly reads hers
    // after the doubling (880 of 1100 for one player: 1320 of 1650 for two), the Vampire Gnat his before it (389 of
    // 1200: 583.5 of 1800)
    [Theory]
    [InlineData(440f, 1.5f, 2f, true, 1320f)]
    [InlineData(389f, 1.5f, 2f, false, 583.5f)]
    [InlineData(440f, 1.5f, 1f, true, 660f)] // the Beastfly before Act 3
    public void A_switch_point_follows_the_health_it_was_read_from(float value, float multiplier, float threaded,
        bool follows, float expected) =>
        Assert.Equal(expected, BossScaling.ScaleThreshold(value, multiplier, threaded, follows));

    [Fact]
    public void The_catalog_says_which_switch_points_follow_it() {
        var phases = BossCatalog.Load("""
            [{"flag": "f", "scene": "s", "gate": "g", "boss": "b", "start": {"kind": "battleScene", "object": "o"},
              "area": {"kind": "room"}, "needs": {}, "hp": 550, "phases": [
              {"object": "b", "fsm": "Control", "var": "P2 HP", "value": 440, "threaded": true},
              {"object": "b", "fsm": "Control", "var": "P3 HP", "value": 247}]}]
            """)[0].Phases;
        Assert.Equal(new[] {true, false}, phases.Select(p => p.Threaded));
    }
}
