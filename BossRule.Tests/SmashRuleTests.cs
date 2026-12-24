using System.Linq;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7 looks) The Last Judge's gate posts, friend first on pair 3: the host's game broke posts (12), (37), (36), the
// friend's (37), (36); each break a roll of its own game's (smashChance 0.303), the broken sprite one of two at random,
// and the host's game had a Tile Smasher touch at x 41.96 the friend's never had (page s's never shown rocks, page v's
// stump in the host's shots alone)
public class SmashRuleTests {
    [Fact]
    public void A_following_game_passes_by_a_bodys_touch_of_a_post_and_no_other() {
        Assert.True(SmashRule.Skips(follows: true, echoing: false, byOwnHero: false));
        Assert.False(SmashRule.Skips(follows: true, echoing: false, byOwnHero: true));  // its own hero's goes on
        Assert.False(SmashRule.Skips(follows: true, echoing: true, byOwnHero: false));  // the scene host's applied here
        Assert.False(SmashRule.Skips(follows: false, echoing: false, byOwnHero: false)); // the scene host rolls its own
    }

    [Fact]
    public void Only_a_break_made_by_this_touch_in_a_game_that_does_not_follow_is_sent() {
        Assert.True(SmashRule.Sends(follows: false, before: false, after: true));
        Assert.False(SmashRule.Sends(follows: false, before: true, after: true));   // broken already
        Assert.False(SmashRule.Sends(follows: false, before: false, after: false)); // the roll missed
        Assert.False(SmashRule.Sends(follows: true, before: false, after: true));   // a follower's own hero's
    }

    // (0.7.1) the Last Judge's broken tiles, a draw of their tilt on each load: the seed is the path's own, so both games agree
    [Fact]
    public void A_tile_draws_by_its_own_path() {
        Assert.Equal(unchecked((int) 0xE40C292Cu), SmashRule.Seed("a"));  // FNV-1a's published value
        var seeds = Enumerable.Range(1, 14).Select(i => SmashRule.Seed($"floor/smash_floor ({i})")).ToList();
        Assert.Equal(14, seeds.Distinct().Count());
    }

    [Fact]
    public void A_sent_break_reads_back_whole_and_a_garbled_one_as_none() {
        const string path = "Boss Scene/Great Gate/SC_0060_sc_post_01 (12)";
        Assert.Equal((path, 1, -7.2534f), SmashRule.Parse(SmashRule.Text(path, 1, -7.2534f)));
        Assert.Equal(("a|b", 0, 359.99997f), SmashRule.Parse(SmashRule.Text("a|b", 0, 359.99997f)));
        Assert.Null(SmashRule.Parse("x"));
        Assert.Null(SmashRule.Parse("1|a|p"));
        Assert.Null(SmashRule.Parse("1|2|"));
    }
}
