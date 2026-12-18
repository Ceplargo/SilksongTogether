using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7 sounds A, NOTES 1723) known differences, 2026-11-19: a dock pipe trapdoor a lever opened opened on the striking
// player's screen only; the other player saw it stay shut.
public class TrapdoorWordsTests {
    [Fact]
    public void Only_this_games_own_opening_of_an_unsaved_trapdoor_is_told() {
        Assert.True(TrapdoorWords.Tells(false, false));
        Assert.False(TrapdoorWords.Tells(true, false)); // another game's word: never told back
        Assert.False(TrapdoorWords.Tells(false, true)); // a saved trapdoor reaches the others by its save
    }

    [Theory]
    [InlineData("Pipe/dock_pipe_trapdoor (2)", 1, false)]
    [InlineData("Pipe/dock_pipe_trapdoor", -1, true)]
    [InlineData("A|B/dock_pipe_trapdoor", -1, false)] // a "|" in the path
    public void A_word_gives_back_its_trapdoor_direction_and_silence(string path, int direction, bool skip) {
        Assert.Equal((path, direction, skip), TrapdoorWords.Parse(TrapdoorWords.Word(path, direction, skip)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Pipe/dock_pipe_trapdoor")]
    [InlineData("Pipe/dock_pipe_trapdoor|x|0")]
    [InlineData("Pipe/dock_pipe_trapdoor|1|2")]
    public void Anything_else_is_not_a_trapdoor_word(string word) => Assert.Null(TrapdoorWords.Parse(word));
}
