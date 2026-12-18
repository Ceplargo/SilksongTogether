using SSMP.Game.Client.Save;
using Xunit;

// probe_geo_rock (0.3.21): the host broke Bone_04's Geo Rock 3 on its third hit, the friend's game on the second
public class GeoRockHoldTests {
    [Fact]
    public void A_count_the_copys_own_hit_reached_is_not_set_again() {
        var hold = new GeoRockHold();
        hold.Received(2, 0f);
        Assert.Null(hold.Due(0.6f, 2));
    }

    [Fact]
    public void A_hit_the_copy_missed_is_set_after_the_grace() {
        var hold = new GeoRockHold();
        hold.Received(2, 0f);
        Assert.Null(hold.Due(0.3f, 3));
        Assert.Equal(2, hold.Due(0.6f, 3));
    }

    [Fact]
    public void A_newer_count_replaces_the_waiting_one() {
        var hold = new GeoRockHold();
        hold.Received(2, 0f);
        hold.Received(1, 0.44f);
        Assert.Null(hold.Due(0.6f, 2));
        Assert.Equal(1, hold.Due(0.95f, 2));
    }

    // Bone_01c's Geo Rock 1 (1), the friend the doer (2026-11-10_180008-world-pair3): the host's 2 arrived, the friend's
    // own next hit made 1, and the held 2 undid it
    [Fact]
    public void A_held_count_never_takes_back_this_games_own_newer_hit() {
        var hold = new GeoRockHold();
        hold.Received(2, 0f);
        Assert.Null(hold.Due(0.6f, 1));
        hold.Received(1, 0.7f);
        Assert.Null(hold.Due(1.3f, 0));
    }

    // the same run: the host's 0 arrived on the friend's rock with 1 left, which stayed in Idle; and Bone_04's Geo Rock 3
    // (2026-12-17_054439-enemies-pair2): a bomb hit it in one game, the other took the count 2 and flung nothing
    [Theory]
    [InlineData(1, 0, 1)] // the friend's rock still stands: broken as the game breaks it
    [InlineData(3, 2, 1)] // a hit the copy missed: this player's pieces of it too
    [InlineData(3, 0, 3)] // each missed hit pays
    [InlineData(0, 0, 0)] // already broken here
    [InlineData(1, 2, 0)] // an older hit's count
    public void Each_hit_this_games_rock_missed_is_played(int local, int arrived, int expected) =>
        Assert.Equal(expected, GeoRockHold.Owed(local, arrived));

    // 0.7, the project's limits on the pay: never twice, only for hits made while this player is in the room
    [Fact]
    public void A_copys_hit_after_its_count_was_paid_is_not_taken() {
        var hold = new GeoRockHold();
        hold.Paid(2);
        Assert.False(hold.LeavesOut(own: true)); // this player's own hit always counts
        Assert.True(hold.LeavesOut(own: false));
        Assert.True(hold.LeavesOut(own: false));
        Assert.False(hold.LeavesOut(own: false)); // a third is a new hit
    }

    [Fact]
    public void A_copys_hit_with_nothing_paid_is_taken() => Assert.False(new GeoRockHold().LeavesOut(own: false));

    [Fact]
    public void A_count_that_arrives_again_pays_nothing_more() {
        var hold = new GeoRockHold();
        hold.Received(2, 0f);
        hold.Received(2, 0.1f);
        Assert.Equal(2, hold.Due(0.7f, 3));
        hold.Received(2, 0.8f);
        Assert.Null(hold.Due(1.4f, 2));
    }

    [Fact]
    public void An_older_count_that_arrives_again_does_not_replace_a_newer_one() {
        var hold = new GeoRockHold();
        hold.Received(1, 0f);
        hold.Received(2, 0.1f);
        Assert.Equal(1, hold.Due(0.7f, 3));
    }

    [Theory]
    [InlineData(false, true, true)] // in the room
    [InlineData(true, true, false)] // the join's own values
    [InlineData(false, false, false)] // still walking in
    public void Only_a_count_that_arrives_in_the_room_pays(bool joining, bool entered, bool expected) =>
        Assert.Equal(expected, GeoRockHold.PaysNow(joining, entered));

    [Fact]
    public void A_count_is_set_once() {
        var hold = new GeoRockHold();
        hold.Received(2, 0f);
        Assert.Equal(2, hold.Due(0.6f, 3));
        Assert.Null(hold.Due(1.0f, 3));
    }
}
