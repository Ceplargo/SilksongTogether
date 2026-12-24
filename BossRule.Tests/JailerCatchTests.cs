using System.Linq;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.7.1 hits: a Slab Jailer's stomp hit a player whose game does not run the room, and never caught them (NOTES 2820).
public class JailerCatchTests {
    [Fact]
    public void The_three_rooms_with_a_jailer_have_the_catch() {
        Assert.True(JailerCatch.HasCatch("Bone_East_04c"));
        Assert.True(JailerCatch.HasCatch("Greymoor_05"));
        Assert.True(JailerCatch.HasCatch("Shadow_21"));
        Assert.False(JailerCatch.HasCatch("Slab_03"));
        Assert.False(JailerCatch.HasCatch(null));
    }

    [Theory]
    [InlineData("Tk2dPlayAnimation", false, null, false)]
    [InlineData("SetInvincible", false, null, false)]
    [InlineData("ActivateGameObject", false, "Capture Cage", false)]
    [InlineData("DoCameraShake", false, null, true)]  // his landing, for a camera that sees it
    public void The_rooms_game_shows_his_side(string step, bool onHero, string? part, bool inView) =>
        Assert.True(JailerCatch.Shows(step, onHero, part, inView));

    [Theory]
    [InlineData("Tk2dPlayAnimationWithEvents", true, null, false)]  // its own hero's clip in the cage
    [InlineData("SetVelocity2d", true, null, false)]
    [InlineData("CallMethodProper", false, null, false)]
    [InlineData("SetPlayerDataVariable", false, null, false)]
    [InlineData("SetPlayerDataBool", false, null, false)]
    [InlineData("CallStaticMethod", false, null, false)]  // HeroSlabCapture.ApplyCaptured
    [InlineData("BeginSceneTransition", false, null, false)]
    [InlineData("AddHP", false, null, false)]
    [InlineData("SendEventByName", false, null, false)]  // his silk drain
    [InlineData("ScreenFlash", false, null, false)]
    [InlineData("SetBoolValue", false, null, false)]  // Catching Hero
    [InlineData("SetPositionToObject2D", false, null, false)]
    [InlineData("DoCameraShake", false, null, false)]
    [InlineData("ActivateGameObject", false, "Black Wipe", false)]
    public void It_leaves_its_own_hero_save_and_screen_alone(string step, bool onHero, string? part, bool inView) =>
        Assert.False(JailerCatch.Shows(step, onHero, part, inView));

    [Fact]
    public void The_two_states_that_wait_for_the_heros_clip_say_which() {
        Assert.Equal(["Catch Recover", "Catch Recover 2"], JailerCatch.States.Where(s => JailerCatch.HeroClip(s) != null));
        Assert.Equal("Collect Normal 1 Q", JailerCatch.HeroClip("Catch Recover"));
        Assert.Null(JailerCatch.HeroClip(null));
    }

    [Fact]
    public void A_catch_runs_on_his_copy_until_the_slab() {
        Assert.Equal(JailerCatch.Next.Goes, Step("Catch Start", runs: true));
        Assert.Equal(JailerCatch.Next.Goes, Step("Pause", runs: true));
        Assert.Equal(JailerCatch.Next.Ends, Step("Start Caged Sequence", applied: true, runs: true));
    }

    private static JailerCatch.Next Step(string state, bool applied = false, bool refused = false, bool runs = false,
        bool originalRuns = false, float goneFor = 0f) =>
        JailerCatch.Step(state, applied, refused, runs, originalRuns, goneFor);

    // ApplyCaptured is the point of no return: the Jailer, the room's game or the connection gone, she still goes
    [Fact]
    public void An_applied_catch_always_ends_in_the_slab_and_never_applies_twice() {
        Assert.Equal(JailerCatch.Next.Ends, Step("Record if Challenge Heard", applied: true, originalRuns: true));
        Assert.Equal(JailerCatch.Next.Ends, Step("Pause", applied: true, goneFor: 60f));
        Assert.Equal(JailerCatch.Next.Ends, Step("Pause", applied: true, refused: true));
        Assert.False(JailerCatch.SendsOn(transitioning: true, 60f));  // his last state's own scene change
        Assert.False(JailerCatch.SendsOn(transitioning: false, 0.1f));
        Assert.True(JailerCatch.SendsOn(transitioning: false, 2f));
    }

    [Fact]
    public void A_refused_catch_lets_the_hero_go_with_no_delivery_broken() {
        Assert.Equal(JailerCatch.Next.Frees, Step("Catch Land", refused: true, runs: true));
        Assert.False(JailerCatch.BreaksDeliveries("Catch Land"));
        Assert.False(JailerCatch.BreaksDeliveries("Catch Recover 2"));
        Assert.True(JailerCatch.BreaksDeliveries("Caught"));
        Assert.True(JailerCatch.BreaksDeliveries("Pause"));
    }

    // the copy catches a delay late: the catch stands wherever the living Jailer is by then, and a dead one catches nobody
    [Theory]
    [InlineData(true, true, false, JailerCatch.Answer.Shows)]
    [InlineData(true, true, true, JailerCatch.Answer.Stands)]  // he holds that game's own hero, or shows another's catch
    [InlineData(true, false, false, JailerCatch.Answer.Refuses)]
    [InlineData(false, true, false, JailerCatch.Answer.Nothing)]  // a third or fourth player's game: no second catch
    [InlineData(false, false, false, JailerCatch.Answer.Nothing)]
    internal void Only_the_rooms_game_answers_a_catch(bool runsRoom, bool alive, bool holding, JailerCatch.Answer answer) =>
        Assert.Equal(answer, JailerCatch.Hears(runsRoom, alive, holding));

    [Fact]
    public void A_copy_gone_mid_catch_goes_on_with_the_original_or_frees_the_hero() {
        Assert.Equal(JailerCatch.Next.TakesOriginal, Step("Caught", originalRuns: true));
        Assert.Equal(JailerCatch.Next.Waits, Step("Caught", goneFor: 0.5f));
        Assert.Equal(JailerCatch.Next.Frees, Step("Catch Land", goneFor: 2f));
        Assert.Equal(JailerCatch.Next.Frees, Step("Uncatch", runs: true));  // killed as he caught
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void A_hero_down_or_between_rooms_is_not_held(bool dead, bool hazard, bool respawning, bool transitioning) {
        Assert.False(JailerCatch.Takes(dead, hazard, respawning, transitioning));
        Assert.True(JailerCatch.Takes(false, false, false, false));
    }

    [Fact]
    public void He_lets_go_once_every_caught_player_is_gone() {
        Assert.False(JailerCatch.LetsGoNow(1, 13f));
        Assert.True(JailerCatch.LetsGoNow(0, 1f));
        Assert.True(JailerCatch.LetsGoNow(1, 25f));
    }

    [Fact]
    public void A_word_reads_back() {
        foreach (var word in new[] { JailerCatch.Word.Caught, JailerCatch.Word.Free, JailerCatch.Word.Refused }) {
            Assert.Equal(("a|b", word), JailerCatch.Parse(JailerCatch.Text("a|b", word)));
        }

        Assert.Null(JailerCatch.Parse("1|"));
        Assert.Null(JailerCatch.Parse("2|x"));
    }
}
