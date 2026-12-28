using BossRule;
using Xunit;

namespace BossRule.Tests;

public class SpitPictureTests {
    [Theory]
    [InlineData("Gooped Start", "Hit")]
    [InlineData("Hit L", "Hit")]
    [InlineData("Gooped Hit", "Hit")]
    [InlineData("Gooped Land", "Land")]
    [InlineData("Struggle", "Shake")]
    [InlineData("Struggle Ready", "Ready")]
    [InlineData("Burst Out", "")]
    [InlineData("Air", "")]
    [InlineData(null, "")]
    public void Each_step_of_the_hold_has_its_look(string? state, string look) => Assert.Equal(look, SpitPicture.Look(state));

    // every step that HeroHide keeps the copy for has a look, so a held player is never without one
    [Theory]
    [InlineData("Gooped Start")]
    [InlineData("Hit R")]
    [InlineData("Struggle Ready")]
    [InlineData("Struggle")]
    public void A_held_player_always_has_a_look(string state) {
        Assert.True(HeroHide.SpitHolds(state));
        Assert.NotEqual("", SpitPicture.Look(state));
    }

    [Theory]
    [InlineData("Hit", "", false, true)]       // caught
    [InlineData("Hit", "Hit", false, false)]   // the same step still
    [InlineData("Hit", "Hit", true, true)]     // caught by a second glob, which takes the first one's place
    [InlineData("Ready", "Land", false, false)] // waiting for a press: the picture stays as it is
    [InlineData("Shake", "Ready", false, true)] // each press shakes again
    [InlineData("", "Ready", false, true)]     // free
    [InlineData("", "", true, false)]
    public void The_room_is_told_of_each_change(string look, string last, bool otherGlob, bool tells) =>
        Assert.Equal(tells, SpitPicture.Tells(look, last, otherGlob));

    [Fact]
    public void A_word_reads_back() =>
        Assert.Equal(("Shake", "Gooped Shake", "", 7, "a|b"), SpitPicture.Parse(SpitPicture.Word("Shake", "Gooped Shake", "", 7, "a|b")));

    [Fact]
    public void The_end_reads_back() => Assert.Equal(("", "", "", 8, "Friend"), SpitPicture.Parse(SpitPicture.Word("", "", "", 8, "Friend")));

    [Theory]
    [InlineData("")]
    [InlineData("Shake|Gooped Shake||x|Friend")]
    [InlineData("Shake|Gooped Shake||3")]
    [InlineData("Shake|Gooped Shake||3|")]
    public void Anything_else_is_not_one(string word) => Assert.Null(SpitPicture.Parse(word));

    // 0.7.3 network: a gull's glob draws its hero by its own sprite, and by states a free glob has too
    [Theory]
    [InlineData("Air", false, "", "")]                   // flies by, nobody in it
    [InlineData("Ground Impact", false, "Gull Fly", "")] // let go
    [InlineData("Hero Caught", true, "", "")]            // its sprite still stands as it flew by: up to 104 degrees off
    [InlineData("Hero Caught", true, "Gull Fly", "Gull Fly")]
    [InlineData("Air", true, "", "Gull Hit")]
    [InlineData("Air", true, "Gull Hit", "Gull Hit")]     // one splash a catch
    [InlineData("Ground Impact", true, "Gull Hit", "Gull Land")]
    [InlineData("Wall Impact", true, "Gull Fly", "Gull Land")]
    [InlineData("Bounce Up", true, "Gull Land", "Gull Land")]
    [InlineData("Air", true, "Gull Land", "Gull Fly")]
    [InlineData("Air Wobble", true, "Gull Fly", "Gull Shake")]
    public void A_gulls_glob_shows_the_player_it_caught(string state, bool caught, string last, string look) =>
        Assert.Equal(look, SpitPicture.GullLook(state, caught, last));

    [Fact]
    public void It_tumbles_in_the_air_and_not_as_it_lands() {
        Assert.Equal(("Hornet Caught", true), (SpitPicture.GullClip("Gull Fly"), SpitPicture.Spins("Gull Fly")));
        Assert.True(SpitPicture.Spins("Gull Hit"));
        Assert.Equal(("Hornet Impact", false), (SpitPicture.GullClip("Gull Land"), SpitPicture.Spins("Gull Land")));
        Assert.False(SpitPicture.Spins("Shake")); // the flies' spit
    }

    [Theory]
    [InlineData(269.6f, true, 270f)]
    [InlineData(15f, false, 15f)]
    [InlineData(-90f, true, -90f)]
    public void Its_turn_reads_back(float angle, bool flipped, float read) =>
        Assert.Equal((read, flipped), SpitPicture.Turned(SpitPicture.Turn(angle, flipped)));

    [Theory]
    [InlineData("")] // the flies' spit
    [InlineData("+")]
    [InlineData("15")]
    public void No_turn_is_none(string turn) => Assert.Null(SpitPicture.Turned(turn));

    [Fact]
    public void A_copy_the_jailer_hides_stays_hidden_after_the_spit() {
        var copies = new HiddenCopies();
        Assert.False(copies.Hides("Friend"));
        copies.Set("Friend", false);
        Assert.True(copies.Hides("Friend"));
        copies.Set("Friend", true);
        Assert.False(copies.Hides("Friend"));
    }
}
