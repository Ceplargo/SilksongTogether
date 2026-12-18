using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds A (the owner, 2026-12-09): the Phantom's blade-on-stone thunk played in the friend's game alone; the scene
// host's count of each damager's thunks is played in the other games
public class ThunkCountsTests {
    [Fact]
    public void The_first_count_seen_plays_none() => Assert.Equal(0, ThunkCounts.ToPlay(-1, 4));

    [Fact]
    public void One_more_plays_one() => Assert.Equal(1, ThunkCounts.ToPlay(4, 5));

    [Fact]
    public void A_lost_snapshot_still_plays_its_thunk() => Assert.Equal(2, ThunkCounts.ToPlay(4, 6));

    [Fact]
    public void The_count_wraps() => Assert.Equal(2, ThunkCounts.ToPlay(255, 1));

    [Fact]
    public void A_long_gap_plays_at_most_Most() => Assert.Equal(ThunkCounts.Most, ThunkCounts.ToPlay(0, 40));

    [Fact]
    public void No_change_plays_none() => Assert.Equal(0, ThunkCounts.ToPlay(7, 7));
}
