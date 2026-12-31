using BossRule;
using Xunit;
using static BossRule.FlyGrab;

namespace BossRule.Tests;

// 0.7.4 Task 6 Step 2: a Gloomfly held only the hero of the game that runs the room.
public class FlyGrabTests {
    [Theory]
    [InlineData("Grab Start")]
    [InlineData("Capture")]
    [InlineData("Capture Rise")]
    [InlineData("Capture Float")]
    [InlineData("Struggle L")]
    [InlineData("Do Struggle")]
    [InlineData("Chomp")]
    [InlineData("Deal Damage To Hero")]
    [InlineData("Chomp End")]
    public void A_hold_lasts_from_the_grab_to_the_last_bite(string state) {
        Assert.True(Holds(state));
        Assert.False(CanShow(true, state));  // it holds its own game's hero
        Assert.False(Ends(state));
    }

    [Theory]
    [InlineData("Attack")]
    [InlineData("Attack End")]
    [InlineData("Wall Bounce")]
    [InlineData("Follow")]
    public void The_rooms_fly_shows_a_hold_wherever_it_has_got_to(string state) {
        Assert.True(CanShow(true, state));
        Assert.False(CanShow(false, state));
        Assert.False(Holds(state));
    }

    [Theory]
    [InlineData("Die")]
    [InlineData("End")]
    [InlineData("Respawn Ready")]
    [InlineData("Leave")]
    [InlineData(null)]
    public void A_fly_that_is_dead_or_not_out_shows_none(string? state) => Assert.False(CanShow(true, state));

    [Fact]
    public void Only_the_rooms_own_fly_dies() {
        Assert.True(Ends("Die"));
        Assert.True(Ends("End"));
        Assert.False(Ends("Ungrab"));  // the held hero's own release
    }

    [Theory]
    [InlineData("SetPositionToObject2D", false, true)]
    [InlineData("Tk2dPlayAnimation", false, true)]
    [InlineData("SetVelocity2d", false, true)]
    [InlineData("SetVelocity2d", true, false)]
    [InlineData("ListenForJump", false, false)]
    [InlineData("RunFSM", false, false)]
    [InlineData("CallMethodProper", true, false)]
    [InlineData("SetBoolValue", false, false)]  // Grabbing Hero: its Die lets that game's own hero go
    [InlineData("FloatCompare", false, false)]  // its bites are told, not timed twice
    [InlineData("DoCameraShakeRepeating", false, false)]
    [InlineData("TransitionToAudioSnapshot", false, false)]
    public void A_shown_hold_leaves_the_rooms_own_hero_alone(string step, bool onHero, bool shown) =>
        Assert.Equal(shown, Shows(step, onHero));

    [Fact]
    public void A_hold_goes_on_until_the_copys_own_script_ends_it() {
        Assert.Equal(Next.Goes, Step(true, "Capture Rise", false, false, false, 0f));
        Assert.Equal(Next.Ended, Step(true, "End", false, false, false, 0f));
        Assert.Equal(Next.Ended, Step(true, "End", true, false, false, 0f));  // let go once, not twice
    }

    [Fact]
    public void A_refused_hold_or_a_hero_leaving_the_room_is_freed() {
        Assert.Equal(Next.Frees, Step(true, "Capture", true, false, false, 0f));
        Assert.Equal(Next.Frees, Step(true, "Capture", false, true, false, 0f));
    }

    [Fact]
    public void A_copy_that_went_is_the_room_changing_hands_or_a_fly_killed() {
        Assert.Equal(Next.TakesOriginal, Step(false, "Capture Rise", false, false, true, 0.1f));
        Assert.Equal(Next.Waits, Step(false, "Capture Rise", false, false, false, 0.5f));
        Assert.Equal(Next.Frees, Step(false, "Capture Rise", false, false, false, 1.1f));
    }

    [Theory]
    [InlineData("Capture")]
    [InlineData("Do Struggle")]
    [InlineData("Chomp")]
    [InlineData(Free)]
    [InlineData(No)]
    public void A_word_reads_back(string word) {
        Assert.Equal((512, word, true, "A|b"), Parse(Text(512, word, true, "A|b")));
        Assert.Equal((0, word, false, "Bob"), Parse(Text(0, word, false, "Bob")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("5|Capture|1")]
    [InlineData("5|Capture|1|")]
    [InlineData("x|Capture|1|Bob")]
    [InlineData("5|Grab Start|1|Bob")]
    public void Any_other_text_is_no_word(string text) => Assert.Null(Parse(text));

    [Theory]
    [InlineData("Abyss_05", true)]
    [InlineData("Abyss_02b", true)]
    [InlineData("Abyss_09", false)]
    [InlineData(null, false)]
    public void Only_rooms_with_flies_are_looked_at(string? scene, bool looked) => Assert.Equal(looked, HasFlies(scene));
}
