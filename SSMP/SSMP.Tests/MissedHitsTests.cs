using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class MissedHitsTests {
    [Fact]
    public void With_no_hit_waiting_it_hands_back_one_shared_empty_list() {
        // (optimization) every entity asks every frame: a new list, two closures and LINQ iterators each time were the
        // largest allocation in a co-op walk (1.3 GB in 30 minutes, the host's game, test PC job 25)
        var hits = new MissedHits();
        var first = hits.DueHits(1.0);
        Assert.Empty(first);
        Assert.Same(first, hits.DueHits(2.0, atOnce: true));
    }

    [Fact]
    public void A_landed_hit_its_copied_swing_showed_is_not_due() {
        var hits = new MissedHits();
        hits.Landed(10.0);
        hits.Shown(10.2);
        Assert.Empty(hits.Due(11.0));
    }

    [Fact]
    public void A_copied_swing_shown_before_the_health_came_answers_it() {
        var hits = new MissedHits();
        hits.Shown(10.0);
        hits.Landed(10.3);
        Assert.Empty(hits.Due(11.0));
    }

    [Fact]
    public void A_landed_hit_no_copied_swing_showed_is_due_once_its_window_passed() {
        // Mossbone Mother's Swoop: her copy trailed her dive, the friend's swing landed on it and its copied swing
        // passed over her in the scene host's game
        var hits = new MissedHits();
        hits.Landed(10.0);
        Assert.Empty(hits.Due(10.4));
        Assert.Single(hits.Due(10.6));
        Assert.Empty(hits.Due(11.0));
    }

    [Fact]
    public void Each_copied_swing_answers_one_landed_hit() {
        var hits = new MissedHits();
        hits.Landed(10.0);
        hits.Landed(10.1);
        hits.Shown(10.2);
        Assert.Single(hits.Due(11.0));
    }

    [Fact]
    public void A_copied_swing_outside_the_window_answers_nothing() {
        var hits = new MissedHits();
        hits.Landed(10.0);
        hits.Shown(10.8);
        Assert.Single(hits.Due(11.0));
        hits.Landed(11.5);
        Assert.Single(hits.Due(12.1));
    }

    [Fact]
    public void A_landed_hit_is_due_with_the_stun_it_had_in_its_game() {
        // a tool's or skill's hit stuns as in the player's own game, not 1
        var hits = new MissedHits();
        hits.Landed(10.0, 0.5f);
        hits.Landed(10.1, 2f);
        Assert.Equal([0.5f, 2f], hits.Due(11.0));
    }

    [Fact]
    public void With_only_landed_hits_each_is_due_at_once_whatever_a_copied_swing_showed() {
        // the ruling after the combined 0.3.15 test runs: copied swings stunned where the friend's swing
        // missed and missed where it landed, so in the scene host's game the friend's landed hits are the only source
        var hits = new MissedHits();
        hits.Landed(10.0, 1f);
        Assert.Equal([1f], hits.Due(10.01, atOnce: true));
        hits.Landed(10.5, 1f);
        hits.Landed(10.52, 1f);
        Assert.Equal([1f, 1f], hits.Due(10.53, atOnce: true));
        Assert.Empty(hits.Due(10.54, atOnce: true));
    }

    [Fact]
    public void Each_enemy_has_its_own_record_until_the_room_changes() {
        MissedHits.Clear();
        MissedHits.For(7).Landed(10.0);
        Assert.Same(MissedHits.For(7), MissedHits.For(7));
        Assert.Empty(MissedHits.For(8).Due(11.0));
        Assert.Single(MissedHits.For(7).Due(11.0));
        MissedHits.For(7).Landed(12.0);
        MissedHits.Clear();
        Assert.Empty(MissedHits.For(7).Due(13.0));
    }

    [Theory]
    [InlineData(5, false, false, true)]
    [InlineData(5, true, false, true)]
    [InlineData(0, true, false, true)] // Grand Mother Silk at 0: the next hit starts her phase
    [InlineData(-35, true, false, true)]
    [InlineData(0, false, false, false)] // one that dies at 0: its death is on its way
    [InlineData(0, true, true, false)]
    public void A_landed_hit_plays_at_0_only_on_an_enemy_left_standing_there(int hp, bool special, bool dead, bool plays) =>
        Assert.Equal(plays, MissedHits.Plays(hp, special, dead));

    [Theory]
    [InlineData(150, 149, 150)] // the replay's own 1 is put back
    [InlineData(1, 1, 1)]
    [InlineData(0, 1, 0)] // at 0 the game leaves it at 1: it must not come back
    [InlineData(-35, 1, -35)]
    [InlineData(20, 20, 20)] // a hit that took nothing
    [InlineData(0, 287, 288)] // P2's health for two players, added on that hit
    [InlineData(-5, 282, 283)]
    [InlineData(3, 290, 291)]
    public void Health_its_script_added_on_the_hit_stays(int before, int after, int left) =>
        Assert.Equal(left, MissedHits.Left(before, after));

    [Theory]
    [InlineData(5, 0, false, true)] // the hit that empties it
    [InlineData(5, -3, false, true)]
    [InlineData(5, 1, true, false)]
    [InlineData(0, -5, true, true)] // Lost Lace, emptied in her cross slash: her script waits for its death again
    [InlineData(-5, -10, false, false)] // its death was heard: once only
    [InlineData(-5, -5, true, false)] // no hit
    [InlineData(-5, 20, true, false)]
    public void A_death_is_asked_for_once_or_again_where_its_script_still_waits(int before, int after, bool waits, bool dies) =>
        Assert.Equal(dies, MissedHits.Dies(before, after, waits));
}
