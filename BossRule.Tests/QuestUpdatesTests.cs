using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.1 S41) Destroy Thread Cores' last kill counts in both games: each showed its own message and told the other
public class QuestUpdatesTests {
    private readonly QuestUpdates _updates = new();

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)] // the two others' notes of one kill, in a third player's game
    public void One_event_told_twice_shows_once(bool firstTheirs, bool secondTheirs) {
        Assert.True(_updates.Shows("Destroy Thread Cores", firstTheirs, 100f));
        Assert.False(_updates.Shows("Destroy Thread Cores", secondTheirs, 100.4f));
    }

    [Fact]
    public void A_wish_taken_finished_and_moved_on_are_told_apart() {
        Assert.True(_updates.Shows(QuestUpdates.Change("Citadel Investigate", done: false), false, 100f));
        Assert.True(_updates.Shows(QuestUpdates.Change("Citadel Investigate", done: true), true, 100.1f));
        Assert.True(_updates.Shows("Citadel Investigate", true, 100.2f));
        Assert.False(_updates.Shows(QuestUpdates.Change("Citadel Investigate", done: false), true, 100.3f));
    }

    [Fact]
    public void This_games_own_two_both_show() {
        Assert.True(_updates.Shows("Steel Sentinel", false, 100f));
        Assert.True(_updates.Shows("Steel Sentinel", false, 101f));
    }

    [Fact]
    public void A_later_event_and_another_wish_show() {
        Assert.True(_updates.Shows("Save the Fleas", true, 100f));
        Assert.True(_updates.Shows("Destroy Thread Cores", true, 100.1f));
        Assert.True(_updates.Shows("Save the Fleas", true, 100f + QuestUpdates.WindowS));
    }
}
