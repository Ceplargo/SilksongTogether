using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// 0.7.1 looks, S45 (known-differences: the sinking and tilting platforms moved on the standing player's screen only)
public class PlatPressesTests {
    private static PlatPress Decide(string state, bool on = true, bool wasOn = true, bool held = false, bool byOther = false,
        bool heroOn = false) => PlatPresses.Decide(state, on, wasOn, held, byOther, heroOn);

    [Fact]
    public void A_copy_lands_stands_and_leaves() {
        Assert.Equal(PlatPress.Land, Decide("Idle", wasOn: false));
        Assert.Equal(PlatPress.None, Decide("Down", held: true));
        Assert.Equal(PlatPress.None, Decide("Creak And Stay Down", held: true));
        Assert.Equal(PlatPress.Release, Decide("Down", on: false, held: true));
        Assert.Equal(PlatPress.None, Decide("Up", on: false));
    }

    [Fact]
    public void This_games_hero_keeps_the_platform_it_stands_on() {
        Assert.Equal(PlatPress.None, Decide("Down", wasOn: false, heroOn: true)); // the copy lands beside it
        Assert.Equal(PlatPress.None, Decide("Down", on: false, heroOn: true)); // and leaves
    }

    [Fact]
    public void This_games_hero_takes_the_platform_a_copy_held() =>
        Assert.Equal(PlatPress.HeroLands, Decide("Down", held: true, heroOn: true));

    [Fact]
    public void The_copy_takes_it_back_with_no_landing_when_this_games_hero_leaves() {
        Assert.Equal(PlatPress.None, Decide("Down")); // the hero's own leaving has not reached the FSM yet
        Assert.Equal(PlatPress.Hold, Decide("Up"));
        Assert.Equal(PlatPress.Hold, Decide("Idle"));
    }

    [Fact]
    public void One_the_room_raised_under_the_copy_goes_down_again() =>
        Assert.Equal(PlatPress.Hold, Decide("Idle", held: true)); // HAZARD RESPAWNED

    [Fact]
    public void One_copy_holds_it_at_a_time() =>
        Assert.Equal(PlatPress.None, Decide("Idle", byOther: true));
}
