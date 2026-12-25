using Xunit;

namespace BossRule.Tests;

/// <summary>The words of a shared world rumble, and which game draws the next one.</summary>
public class RumbleWordsTests {
    [Theory]
    [InlineData("Dust Storm Manager", 0, 1, 2, 12.345678f, 41.5f)]
    [InlineData("a|b/Rumble Manager", 3, 0, -1, 0f, 20f)]
    public void A_draw_comes_back_whole(string path, int group, int which, int sound, float length, float wait) {
        var draw = new RumbleDraw(path, group, which, sound, length, wait);
        Assert.Equal(draw, RumbleWords.Parse(RumbleWords.Word(draw)));
    }

    [Fact]
    public void A_word_reads_the_same_on_a_PC_that_writes_decimals_with_a_comma() {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Assert.Equal("0|1|2|1.5|41.5|Storm", RumbleWords.Word(new RumbleDraw("Storm", 0, 1, 2, 1.5f, 41.5f)));
        } finally {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("0|1|2|1.5|41.5")]
    [InlineData("0|x|2|1.5|41.5|Storm")]
    [InlineData("0|1|2|NaN|41.5|Storm")]
    [InlineData("0|1|2|1.5|-1|Storm")]
    public void Another_word_is_no_draw(string word) => Assert.Null(RumbleWords.Parse(word));

    [Fact]
    public void The_game_that_runs_the_room_draws() => Assert.Null(RumbleWords.Hold(false, 100, 0));

    [Fact]
    public void The_others_draw_none_and_ask_again_in_a_second() => Assert.Equal(1f, RumbleWords.Hold(true, 100, 0));

    [Fact]
    public void The_next_one_to_run_the_room_waits_until_the_storm_the_last_one_planned() =>
        Assert.Equal(30f, RumbleWords.Hold(false, 100, 130));

    [Fact]
    public void A_follower_told_a_long_wait_still_asks_every_second() => Assert.Equal(1f, RumbleWords.Hold(true, 100, 130));
}
