using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class DeadChildrenTests {
    private static bool Gone(bool enemy = true, bool on = false, bool copyGone = false, bool destroys = true, bool special = false, int hp = 45) =>
        DeadChildren.Gone(enemy, on, copyGone, destroys, special, hp);

    [Fact]
    public void An_enemy_whose_copy_died_here_is_gone() => Assert.True(Gone(copyGone: true, hp: 0));

    [Fact]
    public void An_enemy_that_fights_on_behind_its_copy_stays_counted() => Assert.False(Gone());

    [Fact]
    public void One_that_died_before_this_player_came_is_gone() => Assert.True(Gone(hp: 0));

    [Theory]
    [InlineData(false, true, false, true, false, 0)]  // no enemy of SSMP's
    [InlineData(true, true, true, true, false, 0)]    // on: this game's own
    [InlineData(true, false, false, false, false, 0)] // its death only switches it off: the game counts it too
    [InlineData(true, false, false, true, true, 0)]   // a scripted death: the Ward's husks go back into their folder
    public void These_stay_counted(bool enemy, bool on, bool copyGone, bool destroys, bool special, int hp) =>
        Assert.False(DeadChildren.Gone(enemy, on, copyGone, destroys, special, hp));

    [Theory]
    [InlineData(2, 2, false, 0)]  // the courier's two roaches
    [InlineData(2, 1, false, 1)]
    [InlineData(5, 5, true, 5)]   // a hive counts its own dead wasps
    public void The_count_leaves_them_out_unless_an_enemy_counts_its_own(int children, int gone, bool byEnemy, int left) =>
        Assert.Equal(left, DeadChildren.Left(children, gone, byEnemy));
}
