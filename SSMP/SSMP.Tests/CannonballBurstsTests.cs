using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.3) A pirate cannon's ball bursts by the scene host's count of its floor hits.</summary>
public class CannonballBurstsTests {
    [Theory]
    [InlineData("Bay Pirate Cannonball(Clone)", true)]
    [InlineData("Bay Pirate Cannon", false)]
    [InlineData("Trobbio Bomb(Clone)", false)]
    public void Only_the_pirate_cannons_ball_is_counted(string name, bool counted) =>
        Assert.Equal(counted, CannonballBursts.IsBall(name));

    [Theory]
    [InlineData("Air", 2, 0, 0)] // shot: two hits left
    [InlineData("Air", 1, 0, 1)] // bounced once, or struck up by a needle
    [InlineData("Air", 0, 1, 1)] // never in the air with none left: the count stays
    [InlineData("Init", 0, 0, 0)] // a used ball's last count, before its own start sets it again
    [InlineData("Explode", 0, 1, 1)]
    public void The_host_counts_the_hits_of_a_ball_in_the_air(string state, int left, byte before, byte hits) =>
        Assert.Equal(hits, CannonballBursts.Hits(state, left, before));

    [Theory]
    [InlineData(0, -30f, 2)] // the host's has not bounced: a copy that met the floor twice does not burst
    [InlineData(1, 12f, 2)] // it has just bounced and still rises: the copy may still touch the floor
    [InlineData(1, -5f, 1)] // it falls to its last hit: the copy bursts there with it
    public void A_copys_next_hit_bursts_it_only_as_the_hosts_falls_to_its_last(byte hits, float hostVy, int left) =>
        Assert.Equal(left, CannonballBursts.Left(hits, hostVy));

    // 0.7.3: the host's ball slid off a corner of the floor at (12.4, 119.4) without a hit; the copy's own touch there
    // burst it 0.23 s early and a unit up (Bay_Fort_10, 2026-12-26_183100-enemies-pair2)
    [Theory]
    [InlineData(false, 1, true)]
    [InlineData(false, 2, false)] // it only bounces: its own touch
    [InlineData(true, 1, false)] // let go: it bursts by itself
    public void A_copy_leaves_the_floor_hit_that_would_burst_it_to_the_hosts_word(bool released, int left, bool leaves) =>
        Assert.Equal(leaves, CannonballBursts.LeavesFloor(released, left));

    [Theory]
    [InlineData(float.PositiveInfinity, true)] // none yet
    [InlineData(0.02f, false)] // held against a wall by the follow: it touched it again at every physics step
    [InlineData(0.6f, true)] // its next hit: the burst comes about 0.66 s after the bounce
    public void A_copy_takes_no_second_touch_right_after_one(float since, bool takes) =>
        Assert.Equal(takes, CannonballBursts.Touches(since));

    [Theory]
    [InlineData("Impact", "Control", "Bay Pirate Cannonball(Clone)", true)]
    [InlineData("Water", "Control", "Bay Pirate Cannonball(Clone)", false)]
    [InlineData("Impact", "Other", "Bay Pirate Cannonball(Clone)", false)]
    [InlineData("Impact", "Control", "Trobbio Bomb(Clone)", false)]
    public void Only_a_balls_bounce_is_the_hosts_to_ring(string state, string fsm, string name, bool bounce) =>
        Assert.Equal(bounce, CannonballBursts.IsBounce(state, fsm, name));

    [Fact]
    public void One_byte_carries_its_floor_hits_and_its_bounces() {
        var sent = CannonballBursts.WithRing(CannonballBursts.WithRing(0)); // off a wall twice
        Assert.Equal(0, CannonballBursts.HitOf(sent));
        sent = CannonballBursts.WithRing(CannonballBursts.WithHit(sent, 1)); // then off the floor
        Assert.Equal(1, CannonballBursts.HitOf(sent));
        Assert.Equal(3, CannonballBursts.Due(0, sent));
        Assert.Equal(1, CannonballBursts.HitOf(CannonballBursts.WithHit(sent, 1)));
        Assert.Equal(3, CannonballBursts.Due(0, CannonballBursts.WithHit(sent, 0)));
    }

    [Theory]
    [InlineData(4, 5, 0)] // its floor hit alone is no bounce to ring
    [InlineData(4, 6, 1)]
    [InlineData(5, 11, 3)] // two updates lost: the next one's count rings them all
    [InlineData(254, 3, 2)] // the seven bits wrap
    [InlineData(6, 4, 0)] // an older update, come late: none
    public void A_copy_rings_each_of_the_hosts_bounces_once(byte rung, byte host, int due) =>
        Assert.Equal(due, CannonballBursts.Due(rung, host));

    [Fact]
    public void Its_burst_is_its_own_animations() {
        Assert.True(OwnAhead.IsBlast("Bay Pirate Cannonball(Clone)", "Explosion"));
        Assert.False(OwnAhead.IsBlast("Bay Pirate Cannonball(Clone)", "Sprite"));
        Assert.True(ThrownCopies.OwnParts("Bay Pirate Cannonball(Clone)"));
    }
}
