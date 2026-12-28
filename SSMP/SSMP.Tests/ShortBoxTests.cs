using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 hits: Lace's Combo Slash, on two or three frames in the host's game, went on and off in the copy before a physics
// step ran with it at lag 50 (NOTES 1667 (7))
public class ShortBoxTests {
    // 0.7.2: a lost on's box waited for the scene host's next word to go off (NOTES 3012)
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_held_off_needs_no_further_word(bool copyOn) => Assert.True(ShortBox.ReleasesItself(copyOn));

    // 0.7.3: a Bay Prawn back in the water as its slash starts: the slash, held one physics step, turned with its body
    [Theory]
    [InlineData(0f, 45f, false, -45f)]
    [InlineData(0f, 45f, true, 45f)]
    [InlineData(350f, 20f, false, -30f)]
    [InlineData(20f, 350f, false, 30f)]
    [InlineData(30f, 30f, false, 0f)]
    [InlineData(0f, 359.999f, false, 0f)]
    public void A_held_box_is_turned_back_by_its_bodys_turn(float then, float now, bool mirrored, float back) =>
        Assert.Equal(back, ShortBox.TurnBack(then, now, mirrored), 3);

    // 0.7.1: the Coral Judge's short swings at lag 50, her child update's off in the frame the box came on: 12 of the 13
    // missing boxes against 5 of 1,594 shown (NOTES 2886)
    [Fact]
    public void A_child_updates_off_before_any_physics_step_waits() {
        Assert.True(ShortBox.HoldsChildOff(true, 10.00f, 10.00f));
    }

    [Fact]
    public void A_child_updates_off_after_a_physics_step_goes_at_once() {
        Assert.False(ShortBox.HoldsChildOff(true, 10.00f, 10.02f));
    }

    [Fact]
    public void A_child_updates_off_of_a_box_not_shown_goes_at_once() {
        Assert.False(ShortBox.HoldsChildOff(false, 10.00f, 10.00f));
    }

    [Fact]
    public void A_box_a_child_update_switched_off_in_its_hold_is_off_right_after_it() {
        var held = ShortBox.ChildOff(null, 1, true);
        Assert.False(ShortBox.HoldsOff(10.00f, 10.02f)); // the hold ends at the first physics step
        Assert.Equal(((byte) 1, false, true), held); // and this is what is applied then
    }

    [Fact]
    public void The_child_updates_off_replaces_a_held_off_that_left_the_object_on() {
        Assert.Equal(((byte) 2, false, false), ShortBox.ChildOff((2, true, false), 1, true));
    }

    [Fact]
    public void An_off_before_any_physics_step_waits() {
        Assert.True(ShortBox.HoldsOff(10.00f, 10.00f));
    }

    [Fact]
    public void An_off_after_a_physics_step_goes_at_once() {
        Assert.False(ShortBox.HoldsOff(10.00f, 10.02f));
    }

    // At lag 50 with 1% loss the relay dropped the snapshot with Lace's slash on and the next said off: 4 of 4 misses
    // left after the hold (NOTES 1633)
    [Fact]
    public void An_on_count_moved_while_off_is_a_lost_on() {
        Assert.True(ShortBox.LostOn(3, 4, false));
    }

    [Fact]
    public void An_on_count_that_wraps_is_a_lost_on() {
        Assert.True(ShortBox.LostOn(255, 0, false));
    }

    [Fact]
    public void The_same_on_count_is_not() {
        Assert.False(ShortBox.LostOn(4, 4, false));
    }

    [Fact]
    public void A_first_snapshot_is_not() {
        Assert.False(ShortBox.LostOn(-1, 4, false));
    }

    [Fact]
    public void A_box_still_on_is_applied_as_it_comes() {
        Assert.False(ShortBox.LostOn(3, 4, true));
    }

    // The Phantom's Dragoon Down Damager: its own object on all fight, its parent "Dragoon Down" switched; at lag 50
    // with loss her friend's game missed it (2026-12-12_133947-sweep-pair3), and with its on lost for certain 0 of 5
    // (2026-12-12_140328-pair3)
    [Fact]
    public void A_box_whose_parent_is_off_is_not_live() {
        Assert.False(ShortBox.Live(true, true, false));
    }

    [Fact]
    public void A_box_whose_parent_comes_on_is_live() {
        Assert.True(ShortBox.Live(true, true, true));
    }

    [Fact]
    public void A_box_switched_off_is_not_live() {
        Assert.False(ShortBox.Live(false, true, true));
        Assert.False(ShortBox.Live(true, false, true));
    }

    // The Beastfly's Wall Slam Damager at lag 50 (2026-12-11_152605): its replay lost, the scene host's off came
    // 0.047 s into the copy's wait and the box was never shown
    [Fact]
    public void An_off_that_ends_a_wait_shows_the_box() {
        Assert.True(ShortBox.ShowsCutWait(true, false));
    }

    [Fact]
    public void An_off_with_no_wait_does_not() {
        Assert.False(ShortBox.ShowsCutWait(false, false));
    }

    [Fact]
    public void An_on_that_ends_a_wait_does_not() {
        Assert.False(ShortBox.ShowsCutWait(true, true));
    }

    // The Phantom's Dragoon Down Damager, its on lost: a second snapshot with it still off came before a physics step
    // and put it back under its off parent, never seen (2026-12-12_193523-pair3, Downs 3 and 5)
    [Fact]
    public void A_second_snapshot_before_a_physics_step_keeps_the_lifted_box() {
        Assert.True(ShortBox.KeepsLift(true, 4, 4, false, 10.00f, 10.00f));
    }

    [Fact]
    public void A_snapshot_that_turns_the_lifted_box_on_settles_it() {
        Assert.False(ShortBox.KeepsLift(true, 4, 4, true, 10.00f, 10.00f));
    }

    [Fact]
    public void A_snapshot_whose_on_count_moved_settles_it() {
        Assert.False(ShortBox.KeepsLift(true, 4, 5, false, 10.00f, 10.00f));
        Assert.False(ShortBox.KeepsLift(true, -1, 4, false, 10.00f, 10.00f)); // a new scene host
    }

    [Fact]
    public void A_snapshot_after_a_physics_step_settles_it() {
        Assert.False(ShortBox.KeepsLift(true, 4, 4, false, 10.00f, 10.02f));
    }

    [Fact]
    public void A_box_not_lifted_with_its_off_held_is_not_kept() {
        Assert.False(ShortBox.KeepsLift(false, 4, 4, false, 10.00f, 10.00f));
    }

    // The Phantom's Dragoon Down: its own hurt component is off and its child Damager hurts, so its on and off taken in
    // one long frame of her friend's game were not held, and the Damager never showed (2026-12-16_182534-sweep-pair2)
    [Fact]
    public void An_object_whose_own_box_is_off_comes_on() {
        Assert.True(ShortBox.ComesOn(false, false, true, false));
    }

    [Fact]
    public void An_object_whose_own_box_is_off_waits_to_go_off() {
        Assert.True(ShortBox.HoldsSwitch(true, false, false, false, 10.00f, 10.00f));
    }

    [Fact]
    public void An_object_whose_own_box_is_off_goes_off_after_a_physics_step() {
        Assert.False(ShortBox.HoldsSwitch(true, false, false, false, 10.00f, 10.02f));
    }

    [Fact]
    public void An_object_that_stays_is_not_held() {
        Assert.False(ShortBox.HoldsSwitch(true, false, true, false, 10.00f, 10.00f));
        Assert.False(ShortBox.ComesOn(true, false, true, false));
    }

    [Fact]
    public void A_box_switched_by_its_component_is_held_as_before() {
        Assert.True(ShortBox.ComesOn(true, false, true, true));
        Assert.True(ShortBox.HoldsSwitch(true, true, true, false, 10.00f, 10.00f));
    }

    // The pirate Cannon's muzzle flash (0.7.3, NOTES 3674): the shot's message came 0.1 s late, the host's "off" of the
    // flash's 0.1 s box was in already and its next repeat put the box out before a physics step
    [Theory]
    [InlineData(0.1f, 0.15f, 10.1f)]  // its own time from when the flash shows
    [InlineData(0.1f, 0.6f, 0f)]      // the host's went on over half a second ago: the host's word stands
    [InlineData(0.11f, 0.1f, 0f)]       // not a very short box
    [InlineData(0f, 0.1f, 0f)]
    public void A_box_with_its_own_short_timer_runs_it_from_when_it_shows(float timer, float sinceOn, float until) =>
        Assert.Equal(until, ShortBox.OwnUntil(10f, timer, sinceOn), 3);

    [Theory]
    [InlineData(false, 10.02f, true)]
    [InlineData(false, 10.05f, false)]
    [InlineData(true, 10.02f, false)]
    public void Only_an_off_within_that_time_is_left_to_the_timer(bool active, float now, bool leaves) =>
        Assert.Equal(leaves, ShortBox.LeavesOff(active, now, 10.05f));
}
