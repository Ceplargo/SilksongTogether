using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7 hits, C14) The room's game, player 1, counts the other fighters' downs in Moorwing's death count.</summary>
public class DeathCountTests {
    [Fact]
    public void A_friends_down_adds_one_and_the_rooms_own_adds_none() {
        var d = new DeathCount();
        Assert.Equal(1, d.Adds(OutcomeKind.Watch, new ushort[] { 2 }, 1));
        Assert.Equal(0, d.Adds(OutcomeKind.Watch, new ushort[] { 1 }, 1));
    }

    [Fact]
    public void A_wipe_adds_the_friends_not_counted_yet_and_never_twice() {
        var friendFirst = new DeathCount();
        Assert.Equal(1, friendFirst.Adds(OutcomeKind.Watch, new ushort[] { 2 }, 1));
        Assert.Equal(0, friendFirst.Adds(OutcomeKind.Wiped, new ushort[] { 2, 1 }, 1));  // the room's own: its arena
        var friendLast = new DeathCount();
        Assert.Equal(0, friendLast.Adds(OutcomeKind.Watch, new ushort[] { 1 }, 1));
        Assert.Equal(1, friendLast.Adds(OutcomeKind.Wiped, new ushort[] { 1, 2 }, 1));
    }

    [Fact]
    public void A_won_fight_adds_nothing_and_the_next_fight_counts_again() {
        var d = new DeathCount();
        Assert.Equal(1, d.Adds(OutcomeKind.Watch, new ushort[] { 2 }, 1));
        Assert.Equal(0, d.Adds(OutcomeKind.Won, new ushort[] { 2 }, 1));
        Assert.Equal(1, d.Adds(OutcomeKind.Watch, new ushort[] { 2 }, 1));
    }

    [Fact]
    public void Moorwings_two_rooms_count_her_deaths() {
        Assert.Equal("vampireGnatDeaths", DeathCount.Rooms["Greymoor_05"]);
        Assert.Equal("vampireGnatDeaths", DeathCount.Rooms["Greymoor_08"]);
    }
}
