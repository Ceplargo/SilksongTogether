using Xunit;

namespace BossRule.Tests;

/// <summary>
/// The lift to Lace's tower (Cog_Dancers). Before: the host rode up alone with the friend at the door, and a friend in the
/// room as the lift unlocked kept a locked one (probe_lace_lift, b-lift-probe1-p3.log).
/// </summary>
public class LaceLiftRuleTests {
    private static WaitResult With(bool friendAtLift) => WaitRule.Evaluate(new[] {
        new PlayerPresence(1, "Ann", true, true), new PlayerPresence(2, "Bob", true, friendAtLift)
    });

    [Fact]
    public void The_first_ride_waits_for_a_friend_not_at_the_lift() {
        Assert.True(LaceLiftRule.Holds(waitRule: true, riddenBefore: false, With(friendAtLift: false)));
        Assert.False(LaceLiftRule.Holds(waitRule: true, riddenBefore: false, With(friendAtLift: true)));
    }

    [Fact]
    public void A_ride_after_a_loss_does_not_wait() =>
        Assert.False(LaceLiftRule.Holds(waitRule: true, riddenBefore: true, With(friendAtLift: false)));

    [Fact]
    public void The_wait_rule_off_lets_it_go() =>
        Assert.False(LaceLiftRule.Holds(waitRule: false, riddenBefore: false, With(friendAtLift: false)));

    [Fact]
    public void The_waiting_line_names_the_lift() =>
        Assert.Equal("Waiting for Bob (1 of 2 at the lift)", WaitRule.Message(With(friendAtLift: false), LaceLiftRule.Place));

    // from the press box's middle, (39.97, 3.17); a hero on its floor stands at y 4.6 to 5; the bottom door's lands at x 36
    [Theory]
    [InlineData(0f, 1.8f, true)]
    [InlineData(-3.9f, 1.8f, true)]
    [InlineData(4f, 5f, true)] // mid jump
    [InlineData(-7f, 1.8f, false)]
    [InlineData(0f, 12f, false)] // up in the room
    [InlineData(0f, -4f, false)]
    public void At_the_lift_is_beside_its_press_box(float dx, float dy, bool at) => Assert.Equal(at, LaceLiftRule.AtLift(dx, dy));

    [Theory]
    [InlineData(true, "Lock Inspect Idle", true)]
    [InlineData(false, "Lock Inspect Idle", false)]
    [InlineData(true, "Idle Unlocked", false)]
    [InlineData(true, "All Talk A", false)] // its own player still talks there
    [InlineData(true, "Break Lock Pt2", false)] // it unlocks here itself
    public void A_lift_another_game_unlocked_opens_here_from_its_locked_idle(bool unlocked, string state, bool opens) =>
        Assert.Equal(opens, LaceLiftRule.OpensHere(unlocked, state));

    // the fight shuts four gates and the floor; only the talk that begins the quest opened them, in its own player's game
    // (probe_dancers_doors: the other player stayed shut in, and their own talk opened nothing)
    [Theory]
    [InlineData(true, "Lock Inspect Idle", "Closed", true)]
    [InlineData(false, "Lock Inspect Idle", "Closed", false)] // nobody has talked: they stay shut, as in the game alone
    [InlineData(true, "Lock Inspect Idle", "Open", false)] // its own player's talk opened them
    [InlineData(true, "Lock Inspect Idle", "Opened", false)]
    [InlineData(true, "Conductor Talk", "Closed", false)] // its own player still talks there
    [InlineData(true, "Gates Open", "Closed", false)] // they open here themselves
    [InlineData(true, "Gates Close", "Closed", false)] // the fight is on
    public void Gates_another_players_talk_opened_open_here_from_the_waiting_lectern(bool begun, string state, string floor, bool opens) =>
        Assert.Equal(opens, LaceLiftRule.GatesOpenHere(begun, state, floor));

    [Fact]
    public void A_player_rides_along_only_from_the_waiting_lift_on_its_feet_and_in_control() {
        Assert.True(LaceLiftRule.Rides("Idle Unlocked", atLift: true, onGround: true, takesInput: true));
        Assert.False(LaceLiftRule.Rides("Get In Lift Start", atLift: true, onGround: true, takesInput: true));
        Assert.False(LaceLiftRule.Rides("Idle Unlocked", atLift: false, onGround: true, takesInput: true));
        Assert.False(LaceLiftRule.Rides("Idle Unlocked", atLift: true, onGround: false, takesInput: true));
        Assert.False(LaceLiftRule.Rides("Idle Unlocked", atLift: true, onGround: true, takesInput: false));
    }
}
