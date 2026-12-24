using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.1 world, NOTES 3232) A prop broken here is named to the room's other players a moment later, once.</summary>
public class BrokenNewsTests {
    private const float Full = BrokenNews.Wait + BrokenNews.Together + 0.01f;

    [Fact]
    public void A_break_is_named_once_after_the_other_games_own_had_its_time() {
        var news = new BrokenNews();
        Assert.False(news.Waiting);
        news.Broke(3, 10f);
        Assert.Empty(news.Due(10f + BrokenNews.Wait));
        Assert.True(news.Waiting);
        Assert.Equal([3], news.Due(10f + Full));
        Assert.False(news.Waiting);
        Assert.Empty(news.Due(20f));
    }

    [Fact]
    public void Breaks_of_one_moment_go_together_and_a_later_one_waits_its_own_time() {
        var news = new BrokenNews();
        news.Broke(1, 10f);
        news.Broke(2, 10.1f);
        news.Broke(3, 10.6f);
        Assert.Equal([1, 2], news.Due(10f + Full));
        Assert.Equal([3], news.Due(10.6f + Full));
    }

    [Fact]
    public void One_the_other_game_named_first_is_not_named_back() {
        var news = new BrokenNews();
        news.Broke(1, 10f);
        news.Broke(2, 10f);
        news.Known(1);
        Assert.Equal([2], news.Due(10f + Full));
    }

    [Fact]
    public void A_left_rooms_breaks_are_forgotten() {
        var news = new BrokenNews();
        news.Broke(1, 10f);
        news.Clear();
        Assert.Empty(news.Due(10f + Full));
    }
}
