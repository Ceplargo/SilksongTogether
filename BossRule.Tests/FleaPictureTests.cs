using System.Linq;
using BossRule;
using Xunit;
using Part = BossRule.FleaPicture.Part;

namespace BossRule.Tests;

// (0.7.2, NOTES 3460) known differences: the Flea Festival's games were seen on the player's own screen only.
public class FleaPictureTests {
    private static Part At(int index, float x, float y = 0f) => new(index, 0, 7, x, y, 1f, -1.25f, 90f);

    [Fact]
    public void A_word_comes_back_as_it_was_told() {
        var parts = new[] { At(3, 101.25f, -4.5f), At(11, -0.5f) };
        var read = FleaPicture.Parse(FleaPicture.Word("Juggling", 123456, parts, "a|b"));
        Assert.NotNull(read);
        Assert.Equal(("Juggling", 123456, "a|b"), (read!.Value.Game, read.Value.Ms, read.Value.Player));
        Assert.Equal(parts, read.Value.Parts);
    }

    [Fact]
    public void A_game_that_ended_tells_of_no_sprite() => Assert.Empty(FleaPicture.Parse(FleaPicture.Word("Dodging", 5, [], "x"))!.Value.Parts);

    [Theory]
    [InlineData("")]
    [InlineData("Juggling|1|2")]
    [InlineData("Juggling|x||me")]
    [InlineData("Juggling|1|1,2,3|me")]
    [InlineData("Juggling|1|-1,0,0,0,0,0,0,0|me")]
    public void A_broken_word_is_none(string word) => Assert.Null(FleaPicture.Parse(word));

    [Theory]
    [InlineData("Transition To Game", true)]
    [InlineData("Playing", true)]
    [InlineData("Inactive", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void On_from_its_fade_in_to_its_end(string? state, bool plays) => Assert.Equal(plays, FleaPicture.Plays(state));

    [Fact]
    public void It_goes_between_two_words_a_little_behind() {
        var show = new FleaPicture.Show();
        Assert.True(show.Add(1000, [At(0, 0f)], 51f));
        Assert.True(show.Add(1100, [At(0, 1f)], 51.3f)); // 0.2 s late: the quickest word sets the clock
        Assert.Equal(0.5f, show.At(51.05f + FleaPicture.BehindS).Single().X, 2);
        Assert.Equal(1f, show.At(52f).Single().X, 2); // no later word: it stays
    }

    [Fact]
    public void A_new_place_is_no_flight() {
        var show = new FleaPicture.Show();
        show.Add(1000, [At(0, 0f), At(1, 0f)], 51f);
        show.Add(1100, [At(0, 30f)], 51.1f);
        Assert.Equal([0f, 0f], show.At(51.05f + FleaPicture.BehindS).Select(p => p.X));
        Assert.Equal([30f], show.At(51.11f + FleaPicture.BehindS).Select(p => p.X));
    }

    [Fact]
    public void A_word_after_a_later_one_is_not_taken() {
        var show = new FleaPicture.Show();
        show.Add(1100, [At(0, 1f)], 51.1f);
        Assert.False(show.Add(1000, [At(0, 0f)], 51.2f));
    }
}
