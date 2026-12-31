using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.1 looks, S44) known differences, 2026-12-12: each game's lift answers its own hero, so a riding player rose or
// fell on nothing on the other screens.
public class LiftPictureTests {
    [Theory]
    [InlineData("Mines Lift (1)", 35.02f, 8f, "Friend")]
    [InlineData("Lift Group/Hornet_cage_rect_lift_organ (1)", 105.06f, -20.1f, "a|b")] // a "|" in a name
    [InlineData("Mines Lift", 6.021f, 0f, "Friend")]
    public void A_word_gives_back_the_ride(string path, float y, float speed, string player) =>
        Assert.Equal((path, y, speed, player), LiftPicture.Parse(LiftPicture.Word(path, y, speed, player)));

    [Theory]
    [InlineData("")]
    [InlineData("Mines Lift|6|8")]
    [InlineData("Mines Lift|x|8|Friend")]
    public void Not_a_word_is_nothing(string word) => Assert.Null(LiftPicture.Parse(word));

    // the hero's place from the lift's, as probed: 1.55 over a mine lift, 0.2 under Bonetown's, 0.5 under the cage's
    [Theory]
    [InlineData(-0.2f, 1.55f, true)]
    [InlineData(-0.2f, -0.24f, true)]
    [InlineData(-0.2f, -1.0f, true)]
    [InlineData(-0.2f, 4.5f, true)] // a jump on it
    [InlineData(-4.8f, 1.55f, false)] // beside it
    [InlineData(0f, -4f, false)] // under it: it comes down to its own hero, who is not on it
    [InlineData(0f, 25f, false)]
    public void On_the_lift(float dx, float dy, bool on) => Assert.Equal(on, LiftPicture.On(dx, dy));

    // this game's own lift: never hidden from a player on it, or in the shaft as it comes
    [Theory]
    [InlineData(0f, 1.55f, false, true)]
    [InlineData(0f, -20f, true, true)]
    [InlineData(0f, -20f, false, false)]
    [InlineData(-5f, -20f, true, false)] // called down to a player beside the shaft: the ridden one is drawn
    public void This_players_own_lift_is_in_use(float dx, float dy, bool moves, bool uses) =>
        Assert.Equal(uses, LiftPicture.InUse(dx, dy, moves));

    // moves: the lift's step this frame; was: whether the last word had it moving; since: that word's age; off: how far
    // the lift is from where that word has it now
    [Theory]
    [InlineData(true, false, 5f, 0f, true)] // it starts
    [InlineData(false, true, 0.01f, 0f, true)] // it stops
    [InlineData(true, true, 0.1f, 0.1f, false)]
    [InlineData(true, true, 0.21f, 0f, true)]
    [InlineData(true, true, 0.02f, -1.5f, true)] // it caught up after a long frame
    [InlineData(false, false, 0.3f, 0f, false)]
    [InlineData(false, false, 0.51f, 0f, true)] // still on it: a word for a player who comes in, or it is taken for gone
    public void When_it_is_told(bool moves, bool was, float since, float off, bool tells) =>
        Assert.Equal(tells, LiftPicture.Tells(moves, was, since, off));

    [Fact]
    public void Its_speed_is_by_ordinary_frames() {
        Assert.Equal(8f, LiftPicture.Speed(0f, 0.08f, 0.01f, 0.01f), 3); // it sets off
        Assert.Equal(8f, LiftPicture.Speed(8f, 0.08f, 0.01f, 0.01f), 3);
        Assert.Equal(8f, LiftPicture.Speed(8f, 0.07f, 0.19f, 0.01f)); // a long frame's step comes on the next
        Assert.Equal(8f, LiftPicture.Speed(8f, 1.49f, 0.01f, 0.19f));
        Assert.Equal(0f, LiftPicture.Speed(8f, 0f, 0.01f, 0.01f)); // it stopped
        Assert.True(LiftPicture.Speed(8f, 0.2f, 0.01f, 0.01f) is > 8f and < 20f); // the cage gathers way
        Assert.Equal(-8f, LiftPicture.Speed(8f, -0.08f, 0.01f, 0.01f), 3); // it turned round
    }

    [Fact]
    public void Between_words_it_goes_on_at_its_speed_but_not_for_long() {
        Assert.Equal(7f, LiftPicture.At(6f, 8f, 1f / 8f), 3);
        Assert.Equal(9.2f, LiftPicture.At(6f, 8f, 9f), 3);
    }

    [Theory]
    [InlineData(false, 8f, true, true)]
    [InlineData(false, 0.1f, false, false)] // where this game's own lift is: one lift, its own
    [InlineData(true, 8f, true, false)] // (0.7.4) this player uses their own: both are drawn
    [InlineData(true, 0.1f, false, false)] // side by side on it: one lift
    public void Which_lift_is_drawn(bool ownInUse, float apart, bool picture, bool hidesOwn) {
        Assert.Equal(picture, LiftPicture.Shows(ownInUse, apart, true));
        Assert.Equal(hidesOwn, LiftPicture.HidesOwn(ownInUse, picture));
    }

    [Fact]
    public void Switched_off_a_lift_in_use_is_the_only_one() => Assert.False(LiftPicture.Shows(true, 8f, false));
}
