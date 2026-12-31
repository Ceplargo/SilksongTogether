using BossRule;
using Xunit;

namespace BossRule.Tests;

public class WatchRuleTests {
    [Fact]
    public void Stays_with_one_friend_and_a_press_changes_to_the_next() {
        ushort[] living = [4, 1, 7];
        Assert.Equal((ushort) 1, WatchRule.Whom(null, living, false));
        Assert.Equal((ushort) 4, WatchRule.Whom(4, living, false));
        Assert.Equal((ushort) 7, WatchRule.Whom(4, living, true));
        Assert.Equal((ushort) 1, WatchRule.Whom(7, living, true));
    }

    [Fact]
    public void Goes_on_to_the_next_when_the_one_watched_dies_or_leaves() {
        Assert.Equal((ushort) 7, WatchRule.Whom(4, [1, 7], false));
        Assert.Equal((ushort) 1, WatchRule.Whom(9, [1, 7], false));
    }

    [Fact]
    public void Nobody_is_watched_with_nobody_left() => Assert.Null(WatchRule.Whom(4, [], true));
}
