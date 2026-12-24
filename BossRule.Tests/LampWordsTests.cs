using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7 looks) known differences, 0.5 World B's PEAK and WEAVER_SHRINE walks (NOTES 719): a weaver lamp lit with its glow
// and sound on the screen of the player walking past it only; on the other screen it stayed dark and silent.
public class LampWordsTests {
    [Theory]
    [InlineData("Weaver Heat Lamp (2)", true)]
    [InlineData("Group/Weaver Heat Lamp", false)]
    [InlineData("A|B/Weaver Heat Lamp", true)] // a "|" in the path
    public void A_word_gives_back_its_lamp_and_whether_a_hero_is_in(string path, bool inside) =>
        Assert.Equal((path, inside), LampWords.Parse(LampWords.Word(path, inside)));

    [Fact]
    public void Not_a_lamp_word_is_nothing() {
        Assert.Null(LampWords.Parse("Weaver Heat Lamp"));
        Assert.Null(LampWords.Parse("Weaver Heat Lamp|2"));
    }

    // the friend walks past while this game's hero is away: the lamp lights here too
    [Fact]
    public void Another_hero_in_lights_a_dark_lamp() => Assert.Equal(LampStep.Light, LampWords.Step(false, false, true));

    [Fact]
    public void This_games_hero_in_lights_a_dark_lamp() => Assert.Equal(LampStep.Light, LampWords.Step(false, true, false));

    // this game's hero leaves while the other's still stands in it: it stays lit, no exit sound
    [Fact]
    public void One_out_while_another_stays_keeps_it_lit() => Assert.Equal(LampStep.None, LampWords.Step(true, false, true));

    // a second hero in: no second enter sound
    [Fact]
    public void A_second_hero_in_changes_nothing() => Assert.Equal(LampStep.None, LampWords.Step(true, true, true));

    [Fact]
    public void The_last_hero_out_dims_it() => Assert.Equal(LampStep.Dim, LampWords.Step(true, false, false));
}
