using Xunit;
using static BossRule.PinstressRule;

namespace BossRule.Tests;

public class PinstressRuleTests {
    private static Word Now(string mode, bool sits = false, bool beaten = false) => new(mode, 3, sits, beaten, "");

    [Theory]
    [InlineData("Snow Sleep", false, Snow)]
    [InlineData("Hit", false, Snow)]
    [InlineData("Wake 1", false, Stand)]
    [InlineData("Slump Down", false, Asleep)]  // from standing she goes to sleep, sitting
    [InlineData("Slump Down", true, Awake)]  // after a talk with her sitting
    [InlineData("Offer", true, Talk)]
    [InlineData(Held, true, Talk)]
    [InlineData("Accept", false, Fight)]
    [InlineData(Fighting, false, Fight)]
    [InlineData("Sitting Awake 2", true, After)]
    public void Her_scripts_state_says_how_she_is(string state, bool sits, string mode) => Assert.Equal(mode, Mode(state, sits));

    [Theory]
    [InlineData(Snow, Stand, false, "Wake 1")]  // she wakes in every game
    [InlineData(null, Stand, false, "Wake 3")]  // a player who comes in finds her up
    [InlineData(Stand, Asleep, true, "Slump Down")]
    [InlineData(Talk, Asleep, false, "Slump Down")]
    [InlineData(null, Asleep, true, "Set Sitting")]
    [InlineData(Asleep, Awake, true, "Wake To Idle")]
    [InlineData(Awake, Asleep, true, "Back to Sleep")]
    [InlineData(Talk, Awake, true, "Start Sit Awake")]
    [InlineData(Stand, Talk, false, Held)]
    [InlineData(Stand, Fight, false, Fighting)]
    [InlineData(Snow, Snow, false, null)]
    [InlineData(null, Snow, false, null)]  // asleep in the snow is how it begins
    public void A_following_script_goes_where_hers_is(string? from, string to, bool sits, string? state) =>
        Assert.Equal(state, Goes(from, Now(to, sits)));

    [Fact]
    public void After_the_fight_it_knows_whether_she_was_beaten() {
        Assert.Equal("Set Battle Ended", Goes(Fight, Now(After, true, true)));
        Assert.Equal("Set Battle Cancelled", Goes(Fight, Now(After, true)));
    }

    [Fact]
    public void Her_state_comes_back_as_it_went() {
        var word = new Word(Talk, 3, true, false, "friend|2");
        Assert.Equal((State, "friend|2", word), Parse(word.ToString()));
        Assert.Equal((Yes, "friend|2", (Word?) null), Parse("yes|friend|2"));
        Assert.Equal(("", "", (Word?) null), Parse("state|talk"));
    }

    [Fact]
    public void A_following_script_does_not_wake_her_by_its_own_count() {
        Assert.True(IsCut("Hit", "WAKE"));
        Assert.False(IsCut("Hit", "FINISHED"));  // back to sleep
        Assert.False(IsCut("Meet Ready", "INTERACT"));  // its player may talk to her
    }

    [Theory]
    [InlineData(Asleep, true)]
    [InlineData(Snow, false)]
    [InlineData(Talk, false)]
    [InlineData(Fight, false)]
    public void A_talk_starts_only_as_she_waits_for_one(string mode, bool waits) => Assert.Equal(waits, Waits(mode));
}
