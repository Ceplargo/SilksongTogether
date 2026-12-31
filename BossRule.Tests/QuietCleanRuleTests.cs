using System.Collections.Generic;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.4, NOTES 4003) the whole game stopped for 0.1 s when its memory was full, wherever the player just was
public class QuietCleanRuleTests {
    private static readonly (float X, float Y) Here = (50f, 10f);
    private static readonly List<(float X, float Y)> Nobody = new();

    [Theory]
    [InlineData(513, 60, true)]
    [InlineData(1100, 3600, true)]
    [InlineData(512, 3600, false)] // half full, not over it
    [InlineData(300, 3600, false)]
    [InlineData(900, 59.9, false)] // it did so within the last minute
    public void Due_over_half_and_once_a_minute(double heapMb, double sinceS, bool due) =>
        Assert.Equal(due, QuietCleanRule.Due(heapMb, 1024, 0, sinceS));

    [Theory] // a long session keeps more than half: a clean-up then has to be worth its stop
    [InlineData(620, false)]
    [InlineData(630, true)]
    public void Due_only_with_enough_new_since_the_last(double heapMb, bool due) =>
        Assert.Equal(due, QuietCleanRule.Due(heapMb, 1024, 500, 3600));

    [Fact]
    public void Due_the_first_time() => Assert.True(QuietCleanRule.Due(600, 1024, 0, double.PositiveInfinity));

    [Fact]
    public void An_empty_room_is_calm() => Assert.False(QuietCleanRule.Fight(true, Here, Nobody, Nobody));

    [Theory]
    [InlineData(64.9f, 10f, true)]
    [InlineData(35.1f, 18.9f, true)]
    [InlineData(65.1f, 10f, false)] // off the screen to the side
    [InlineData(50f, 19.1f, false)] // and above it
    public void An_enemy_on_this_players_screen_is_a_fight(float x, float y, bool fight) =>
        Assert.Equal(fight, QuietCleanRule.Fight(false, Here, Nobody, new[] { (x, y) }));

    [Theory]
    [InlineData(true, true)] // this game runs the enemy the other player fights: it would stand still for them
    [InlineData(false, false)]
    public void An_enemy_on_another_players_screen_counts_in_the_game_that_runs_it(bool runsRoom, bool fight) =>
        Assert.Equal(fight, QuietCleanRule.Fight(runsRoom, Here, new[] { (200f, 10f) }, new[] { (205f, 12f) }));
}
