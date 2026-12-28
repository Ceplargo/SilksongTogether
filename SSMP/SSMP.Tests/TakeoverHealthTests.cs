using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class TakeoverHealthTests {
    // (0.7) Dock_03's Dock Flyer Amb: the friend's hit took its copy from 30 to 22, and the original took over at 30
    [Fact]
    public void A_players_own_hit_lowers_the_original_too() => Assert.Equal(22, TakeoverHealth.OriginalAfter(30, 22));

    // a hit of 5 here not sent yet, then the runner's of 8: that change already gave the original both (17), so the send
    // after it takes nothing off again
    [Fact]
    public void Two_hits_in_one_moment_are_each_taken_once() => Assert.Equal(17, TakeoverHealth.OriginalAfter(17, 17));

    [Fact]
    public void An_enemy_killed_by_a_hit_the_old_runner_never_answered_dies() =>
        Assert.True(TakeoverHealth.Dies(killPending: true, hp: -3, originalDead: false, originalOut: true));

    [Theory]
    [InlineData(false, 0, false, true)]  // the runner had it alive at 0 (a phase), or its death came: none pending
    [InlineData(true, 12, false, true)]  // it healed, or went on to its next phase, since
    [InlineData(true, -3, true, true)]   // dead already: not twice
    [InlineData(true, -3, false, false)] // not out
    public void No_other_enemy_dies_at_a_takeover(bool killPending, int hp, bool originalDead, bool originalOut) =>
        Assert.False(TakeoverHealth.Dies(killPending, hp, originalDead, originalOut));

    // (0.7.3) Bay_05's Blade Spider: last hurt at epoch 0, the friend out and back in at the room's 1; its killing hit,
    // sent at 0, was dropped
    [Theory]
    [InlineData(1u, 0u, 1u)]
    [InlineData(2u, 2u, 2u)] // no change of runner since the last hit
    [InlineData(2u, 3u, 3u)] // hurt under a newer runner than this game knows yet
    public void A_health_kept_from_before_a_takeover_does_not_take_the_rooms_epoch_back(uint room, uint snapshot, uint expected) =>
        Assert.Equal(expected, TakeoverHealth.SnapshotEpoch(room, snapshot));

    // (0.7.1 hits) the friend's poison on its copy: the pouch's two ticks, one left when the host walked out
    [Fact]
    public void A_poison_with_hits_left_moves_to_the_original() => Assert.True(TakeoverHealth.MovesTag(1));

    // a tag its source keeps on while it touches (no hit count), or a poison at its end
    [Fact]
    public void A_tag_with_no_hits_left_stays() => Assert.False(TakeoverHealth.MovesTag(0));
}
