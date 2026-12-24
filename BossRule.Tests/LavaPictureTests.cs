using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.1 looks, S19) known differences, 2026-12-17: the Lava Challenge's platform under a player back from the lava came
// up on that player's screen only.
public class LavaPictureTests {
    // Appear ends in the frame it starts, so a once-a-frame read sees Idle first
    [Theory]
    [InlineData("Appear Setup", "Appear")]
    [InlineData("Appear Setup", "Idle")]
    [InlineData("Away", "Idle")]
    public void It_came_up(string before, string now) => Assert.True(LavaPicture.Change(before, now));

    [Theory]
    [InlineData("Appear", "Idle")] // already told
    [InlineData("Idle", "Drop Antic")] // the picture plays its own drop, on the same times
    [InlineData("Drop Antic", "Drop")]
    [InlineData("Drop", "Away")]
    [InlineData("Away", "Appear Setup")] // the hero fell: nothing to see until they are back
    [InlineData("Idle", "Idle")]
    [InlineData(null, "Idle")] // this game came into the room, or only just found the platform
    public void Nothing_to_tell(string? before, string now) => Assert.Null(LavaPicture.Change(before, now));

    // the hero fell again before it dropped: it goes at once on their screen
    [Theory]
    [InlineData("Idle")]
    [InlineData("Drop Antic")]
    [InlineData("Drop")]
    public void It_went_early(string before) => Assert.False(LavaPicture.Change(before, "Appear Setup"));

    [Theory]
    [InlineData("Friend", true)]
    [InlineData("a|b", false)] // a "|" in a name
    public void A_word_gives_back_its_player_and_whether_it_is_up(string player, bool up) =>
        Assert.Equal((player, up), LavaPicture.Parse(LavaPicture.Word(player, up)));

    [Fact]
    public void Not_a_word_is_nothing() {
        Assert.Null(LavaPicture.Parse("Friend"));
        Assert.Null(LavaPicture.Parse("Friend|2"));
    }
}
