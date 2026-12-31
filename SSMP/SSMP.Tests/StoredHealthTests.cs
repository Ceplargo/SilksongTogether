using SSMP.Game.Server;
using Xunit;

namespace SSMP.Tests;

public class StoredHealthTests {
    [Theory]
    [InlineData(5, 45, 40)]  // the friend's hit arrives after the host's
    [InlineData(40, 45, 5)]  // and before it
    public void Two_hits_that_crossed_are_both_taken_off(int kept, int previous, int next) =>
        Assert.Equal(0, StoredHealth.After(kept, 1, previous, next, 1));

    [Fact]
    public void A_hit_after_the_last_one_leaves_the_senders_number() => Assert.Equal(35, StoredHealth.After(40, 1, 40, 35, 1));

    [Theory]
    [InlineData(35, 40, 60)]  // the friend's hit arrives before the scene host's heal
    [InlineData(60, 40, 35)]  // and after it
    public void A_heal_and_a_hit_that_crossed_both_count(int kept, int previous, int next) =>
        Assert.Equal(55, StoredHealth.After(kept, 1, previous, next, 1));

    [Fact]
    public void One_brought_back_from_0_has_the_scene_hosts_number() => Assert.Equal(45, StoredHealth.After(-5, 1, 0, 45, 1));

    [Fact]
    public void A_change_from_before_a_takeover_is_left_out() => Assert.Equal(30, StoredHealth.After(30, 2, 45, 40, 1));

    [Fact]
    public void The_first_change_after_a_takeover_stands() => Assert.Equal(35, StoredHealth.After(50, 1, 40, 35, 2));
}
