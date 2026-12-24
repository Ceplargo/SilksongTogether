using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

// (0.7.1) A rosary string's beads fell 0.5 s late beside another player (NOTES 2686): its count waited for the copy of
// their swing. The count is now paid at once and that copy left out
public class PaidHitsTests {
    [Fact]
    public void A_paid_hits_copy_is_left_out_once() {
        var hits = new PaidHits();
        hits.Paid(10f);
        Assert.True(hits.LeavesOut(remote: true, 10.1f));
        Assert.False(hits.LeavesOut(remote: true, 10.2f)); // their next swing, its count not here yet
    }

    [Fact]
    public void Two_paid_hits_leave_out_two_copies() {
        var hits = new PaidHits();
        hits.Paid(10f);
        hits.Paid(10f);
        Assert.True(hits.LeavesOut(remote: true, 10.1f));
        Assert.True(hits.LeavesOut(remote: true, 10.5f));
        Assert.False(hits.LeavesOut(remote: true, 10.6f));
    }

    [Fact]
    public void This_players_own_hit_and_a_world_objects_always_count() {
        var hits = new PaidHits();
        hits.Paid(10f);
        Assert.False(hits.LeavesOut(remote: false, 10.1f));
        Assert.True(hits.LeavesOut(remote: true, 10.2f)); // and the paid one's copy is still left out
    }

    [Fact]
    public void A_copy_that_never_landed_is_forgotten() {
        var hits = new PaidHits();
        hits.Paid(10f);
        Assert.False(hits.LeavesOut(remote: true, 10f + PaidHits.LastsS + 0.1f));
    }
    [Theory]
    [InlineData(-1, 2, true)] // a Silk Spear's, all of it
    [InlineData(-1, 0, false)] // a needle's
    [InlineData(1, 2, false)] // the last one
    [InlineData(-1, 1, false)] // two needle hits close together
    public void A_rise_to_the_last_is_one_hit(int state, int value, bool one) =>
        Assert.Equal(one, PaidHits.IsOneHit(state, value, last: 2));
}
