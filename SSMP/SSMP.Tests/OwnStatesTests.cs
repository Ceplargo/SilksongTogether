using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B: the Bell Beast's AtkBells rang twice a bounce in the other game (2026-12-07_143722-sweep): Give set the
// host's Bounce again 60 ms after the copy's own
public class OwnStatesTests {
    [Fact]
    public void An_atk_bell_that_just_bounced_itself_keeps_its_own_state() {
        Assert.True(OwnStates.Skips("BoneBeast AtkBell L", "Control", "Bounce", 0.06f));
        Assert.True(OwnStates.Skips("BoneBeast AtkBell R", "Control", "First Bounce", 0.1f));
    }

    [Fact]
    public void Every_other_state_is_given() {
        Assert.False(OwnStates.Skips("BoneBeast AtkBell L", "Control", "Bounce", 0.4f)); // no own bounce lately: missed
        Assert.False(OwnStates.Skips("BoneBeast AtkBell L", "Control", "Bounce", float.PositiveInfinity)); // never
        Assert.False(OwnStates.Skips("BoneBeast AtkBell L", "Control", "Dormant", 0.06f));
        Assert.False(OwnStates.Skips("BoneBeast DropBell M", "Control", "Bounce", 0.06f));
        Assert.False(OwnStates.Skips("BoneBeast AtkBell L", "Other", "Bounce", 0.06f));
    }

    // 0.7 sounds B: the Widow's bells (Spinner AtkBell, flung) rang again in the other game: placed from the host's update
    // from before its own turn, the copy crossed the wall line or the ground line again (Air's CheckXPosition and
    // CheckYPosition), and the host's same state was then given too (the four orders on ours 529f4882, SSMP 3ce4f00:
    // bell_ball_bounce, bell_impact_new_bell and bell_goomba_emerge_from_under extra in each)
    [Fact]
    public void A_widow_bell_lists_its_wall_bounce_and_end_states() {
        Assert.True(OwnStates.Lists("Spinner AtkBell(Clone)", "Control", "Wall L"));
        Assert.True(OwnStates.Lists("Spinner AtkBell(Clone)", "Control", "End Pause"));
        Assert.False(OwnStates.Lists("Spinner AtkBell(Clone)", "Control", "Air"));
        Assert.False(OwnStates.Lists("Spinner AtkBell(Clone)", "Other", "Wall L"));
        Assert.True(OwnStates.Skips("Spinner AtkBell(Clone)", "Control", "Wall R", 0.06f));
        Assert.True(OwnStates.Skips("Spinner AtkBell(Clone)", "Control", "End Pause", 0.06f));
    }

    [Fact]
    public void A_bell_that_turned_at_a_wall_keeps_its_own_motion_until_the_hosts_turns() {
        // its own Wall L sent it right (+6); the host's update in hand still goes left
        Assert.True(OwnStates.Holds("Wall L", 0.05f, "Air", -6f, 2f, 6f));
        Assert.False(OwnStates.Holds("Wall L", 0.05f, "Air", 5f, 2f, 6f)); // the host's has turned too
        Assert.False(OwnStates.Holds("Wall L", 0.3f, "Air", -6f, 2f, 6f)); // past MaxHold
        Assert.False(OwnStates.Holds("Wall R", 0.05f, "Wall R", 6f, 2f, -6f)); // the host's says the same state
    }

    [Fact]
    public void A_bell_whose_own_wall_turn_left_it_still_follows_once_the_hosts_has_turned() {
        // (0.7 sounds B) its own Wall L reversed an x speed of 0: still at the line, while the host's update shows its
        // bell gone right (2026-12-11_213242-sweep Chase Antic: pinned at x 37.80 for 0.45 s, landed under it, snapped)
        Assert.False(OwnStates.Holds("Wall L", 0.05f, "Air", 5f, 2f, 0f));
        Assert.False(OwnStates.Holds("Wall R", 0.05f, "Air", -5f, 2f, 0f));
        // the host's update in hand from before its turn: still held, its x speed toward that wall
        Assert.True(OwnStates.Holds("Wall L", 0.05f, "Air", -6f, 2f, 0f));
        Assert.True(OwnStates.Holds("Wall R", 0.05f, "Air", 6f, 2f, 0f));
    }

    [Fact]
    public void A_bell_that_bounced_or_ended_itself_keeps_its_own_motion_until_the_host_does() {
        Assert.True(OwnStates.Holds("Bounce", 0.05f, "Launch Air", 0f, -9f, 0f));
        Assert.False(OwnStates.Holds("Bounce", 0.05f, "Air", 0f, 30f, 0f)); // the host's rises
        Assert.True(OwnStates.Holds("End Pause", 0.1f, "Air", 3f, -12f, 3f));
        Assert.False(OwnStates.Holds("End Pause", 0.1f, "End Pause", 3f, -12f, 3f));
        Assert.False(OwnStates.Holds("End Pause", -0.1f, "Air", 3f, -12f, 3f)); // not yet
    }

    [Fact]
    public void A_bell_that_came_out_under_its_ground_line_follows_the_hosts_rising_one() {
        // (0.7.2, NOTES 3228) made at y 7.28 to 7.31 under its line (7.4), End Pause rang it; kept there, its Air rang it again
        Assert.False(OwnStates.Holds("End Pause", 0.02f, "Air", 3f, 20f, 3f, underLine: true));
        Assert.True(OwnStates.Holds("End Pause", 0.02f, "Air", 3f, -12f, 3f, underLine: true)); // the host's still falls
        Assert.True(OwnStates.Holds("End Pause", 0.02f, "Air", 3f, 20f, 3f)); // over its line: as before
        Assert.True(OwnStates.Holds("Wall L", 0.05f, "Air", -6f, 2f, 0f, underLine: true)); // the others as they were
    }

    [Fact]
    public void A_bell_its_own_fsm_set_back_on_the_wall_line_turned_itself() {
        // 2026-12-07_210312 forced, the friend's copy: placed at 37.54 going left, its Wall L set it at 37.8
        Assert.True(OwnStates.JumpedBack(0.26f, -10f));
        Assert.True(OwnStates.JumpedBack(-0.2f, 8f)); // Wall R
        Assert.False(OwnStates.JumpedBack(-0.17f, -10f)); // its own motion, along its speed
        Assert.False(OwnStates.JumpedBack(0.02f, -10f)); // too small to be a wall
        Assert.False(OwnStates.JumpedBack(0.3f, 0f)); // no speed given
    }

    [Fact]
    public void A_wall_turn_is_read_only_near_that_wall_s_line() {
        // 2026-12-12_133951-pair2: the friend's copy went back from 58.47 to 58.83 going left, mid-room (lines 37.8 and 66 here)
        Assert.False(OwnStates.AtLine("Wall L", 58.83f, 37.8f, 66f));
        Assert.False(OwnStates.AtLine("Wall R", 50f, 37.8f, 66f));
        Assert.True(OwnStates.AtLine("Wall L", 37.9f, 37.8f, 66f)); // set on the line, 0.1 inside
        Assert.True(OwnStates.AtLine("Wall R", 65.2f, 37.8f, 66f)); // within WallTurns.Near
        Assert.True(OwnStates.AtLine("Bounce", 50f, 37.8f, 66f)); // not a wall
        Assert.True(OwnStates.AtLine("Wall L", 58.83f, float.NaN, float.NaN)); // no lines: as before
    }
}
