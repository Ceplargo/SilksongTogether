using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.7.3 (NOTES 3698): a Clam Goomba held only the hero of the game that runs the room; the other player lost 2 masks to its
// charge and was never held.
public class ClamGrabTests {
    [Theory]
    [InlineData("Bay_Island_Clam", true)]
    [InlineData("Bay_Cave_05", true)]
    [InlineData("Bay_Cave_11", false)]
    [InlineData(null, false)]
    public void Only_the_two_rooms_with_goombas_are_looked_at(string? scene, bool looked) =>
        Assert.Equal(looked, ClamGrab.HasClams(scene));

    [Theory]
    [InlineData("Clam Goomba (5)(Clone)", "Clam Goomba (5)")]
    [InlineData("Clam Goomba", "Clam Goomba")]
    [InlineData("Clam Goomba Bomb Effects", null)]
    [InlineData("Clam Ground (2)", null)]
    public void A_goomba_and_its_copy_have_one_name(string name, string? word) => Assert.Equal(word, ClamGrab.Clam(name));

    [Theory]
    [InlineData("Charge")]
    [InlineData("Charge End")]  // the word comes a delay late
    [InlineData("Face Hero")]
    [InlineData("Walk")]
    public void The_rooms_clam_shows_another_players_hold(string state) => Assert.True(ClamGrab.Shows(true, true, state));

    [Fact]
    public void A_clam_that_holds_its_own_games_hero_goes_on() {
        foreach (var state in new[] { "Grab Start", "Grabbed", "Chomp", "Throw Hero" }) {
            Assert.True(ClamGrab.Holds(state));
            Assert.False(ClamGrab.Shows(true, true, state));
        }

        Assert.False(ClamGrab.Holds("Spit Anim"));
    }

    [Fact]
    public void A_clam_blowing_up_or_dead_or_run_elsewhere_shows_nothing() {
        foreach (var state in new[] { "Grab Bomb", "Grab Dust Bomb", "Grab Lightning", "Swallow Object",
                     "Throw Hero If Grabbed", "Explode", "Death", "Ungrab Hero", "Die", null })
            Assert.False(ClamGrab.Shows(true, true, state));
        Assert.False(ClamGrab.Shows(false, true, "Charge"));
        Assert.False(ClamGrab.Shows(true, false, "Charge"));
    }

    [Theory]
    [InlineData("SetPositionToObject2D", true)]
    [InlineData("RunFSM", true)]
    [InlineData("SetHeroSceneTransitionBlock", true)]
    [InlineData("SetBoolValue", true)]  // Grabbing Hero: its Death hurts whom it holds
    [InlineData("Tk2dPlayAnimation", false)]
    [InlineData("SetInvincible", false)]
    [InlineData("PlayAudioEvent", false)]
    [InlineData("DoCameraShake", false)]
    public void A_shown_hold_leaves_the_rooms_own_hero_alone(string step, bool off) => Assert.Equal(off, ClamGrab.ActsOnHero(step));

    [Theory]
    [InlineData("Chomp Hornet", true)]
    [InlineData("Chomp Hornet Pearl", true)]
    [InlineData("Spit Hornet", false)]
    [InlineData("Bomb Chomp", false)]
    [InlineData(null, false)]
    public void Both_chomp_clips_are_the_hold(string? clip, bool chews) => Assert.Equal(chews, ClamGrab.Chews(clip));

    private static ClamGrab.Next Step(bool gone = false, bool own = false, bool down = false, bool leaving = false, bool chewed = true,
        bool chews = true, float age = 1f) => ClamGrab.Step(gone, own, down, leaving, chewed, chews, age, 1.2f);

    [Fact]
    public void Held_until_the_copy_has_chewed() {
        Assert.Equal(ClamGrab.Next.Holds, Step(chewed: false, chews: false, age: 0.1f));  // the room has not heard yet
        Assert.Equal(ClamGrab.Next.Holds, Step());
        Assert.Equal(ClamGrab.Next.Throws, Step(chews: false));
    }

    [Fact]
    public void A_hold_the_room_never_shows_still_ends() {
        Assert.Equal(ClamGrab.Next.Holds, Step(chewed: false, chews: false, age: 1.3f));
        Assert.Equal(ClamGrab.Next.Throws, Step(chewed: false, chews: false, age: 2.3f));
        Assert.Equal(ClamGrab.Next.Throws, Step(age: 2.3f));
    }

    [Fact]
    public void A_clam_this_game_took_over_mid_hold_throws_its_hero() {  // let go in its body, she lost 2 masks to it
        Assert.Equal(ClamGrab.Next.Throws, Step(gone: true, own: true));
        Assert.Equal(ClamGrab.Next.Frees, Step(gone: true, own: true, down: true));
        Assert.Equal(ClamGrab.Next.Frees, Step(gone: true, own: true, leaving: true));
    }

    [Fact]
    public void A_clam_or_hero_gone_frees_with_no_second_bite() {
        Assert.Equal(ClamGrab.Next.Frees, Step(gone: true));
        Assert.Equal(ClamGrab.Next.Frees, Step(down: true));
        Assert.Equal(ClamGrab.Next.Frees, Step(leaving: true, chews: false));
    }
}
