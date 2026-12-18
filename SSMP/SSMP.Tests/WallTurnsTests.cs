using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B (NOTES 1761): the friend's copy of a Widow's bell missed the wall turn the host's update showed
public class WallTurnsTests {
    private static readonly int Bell = WallTurns.Row("Spinner AtkBell(Clone)", "Control");

    private static string? Turn(float lastVx, float vx, float x, float y = 17f, float copyY = 17f, string copy = "Air",
        string host = "Air", string? own = null, float since = float.PositiveInfinity) =>
        WallTurns.Turn(Bell, copy, host, lastVx, vx, x, y, copyY, 37.7f, 67.3f, 7.5f, own, since);

    [Fact]
    public void A_turn_the_update_shows_is_made_at_its_wall() {
        Assert.Equal("Wall L", Turn(-11.3f, 11.3f, 38.03f));
        Assert.Equal("Wall R", Turn(11.3f, -11.3f, 66.97f));
    }

    [Fact]
    public void Not_twice_when_its_own_fsm_turned_there() {
        Assert.Null(Turn(-11.3f, 11.3f, 38.03f, own: "Wall L", since: 0.05f));
        Assert.Equal("Wall L", Turn(-11.3f, 11.3f, 38.03f, own: "Wall R", since: 0.05f));
        Assert.Equal("Wall L", Turn(-11.3f, 11.3f, 38.03f, own: "Wall L", since: 1f));
    }

    [Fact]
    public void Not_away_from_a_wall_landed_or_in_another_state() {
        Assert.Null(Turn(-11.3f, 11.3f, 45f)); // a turn away from the walls (a tink)
        Assert.Null(Turn(-11.3f, -11.3f, 38.03f)); // no flip
        Assert.Null(Turn(-11.3f, 11.3f, 38.03f, host: "Launch Air"));
        Assert.Null(Turn(-11.3f, 11.3f, 38.03f, copy: "Launch Air"));
        Assert.Null(Turn(float.NaN, 11.3f, 38.03f)); // its first update
        Assert.Equal(-1, WallTurns.Row("BoneBeast AtkBell L", "Control"));
    }

    // 0.7 sounds B (NOTES 2724): the host's bell turned and landed in the next frame; the copy still flew when that
    // update came (the corner leg, 2026-12-11_220218-pair2), above or under the ground line
    [Fact]
    public void A_flying_copy_turns_at_the_wall_the_hosts_landed_update_shows() {
        Assert.Equal("Wall L", Turn(-1.5f, 1.5f, 37.83f, y: 6.78f, copyY: 7.9f, host: "End Pause"));
        Assert.Equal("Wall R", Turn(11.3f, -11.3f, 67.2f, y: 6.9f, copyY: 7.3f, host: "End Pause"));
        Assert.Null(Turn(-1.5f, -1.5f, 37.83f, y: 6.78f, host: "End Pause")); // landed at the wall without a turn
        Assert.Null(Turn(-1.5f, 1.5f, 37.83f, y: 6.78f, host: "End Pause", own: "Wall L", since: 0.05f)); // it turned there
    }

    // 0.7 sounds B (NOTES 2724): the host's bell turned in its last frame above the ground line, so its update shows it
    // in Air under that line, or the copy is under it (measure/sb-wall-print2, run 2026-12-11_221250-pair2's corners)
    [Fact]
    public void A_flying_copy_turns_at_the_ground_line_too() {
        Assert.Equal("Wall R", Turn(11.31f, -11.31f, 66.97f, y: 6.91f, copyY: 6.55f));
        Assert.Equal("Wall R", Turn(11.31f, -11.31f, 67.2f, y: 7.64f, copyY: 6.93f));
        Assert.Equal("Wall L", Turn(-1.23f, 1.23f, 37.8f, y: 7.95f, copyY: 7.0f));
        Assert.Null(Turn(11.31f, -11.31f, 66.97f, y: 6.91f, copyY: 6.55f, own: "Wall R", since: 0.01f)); // it turned there
    }

    // 0.7 hits (NOTES 2685): given Air through Bounce past the wall line, the copy ran on through Wall R in that same step
    // and rang; the host's update shows that turn, and the copy rang it a second time (2026-12-17_025720-sweep-pair2)
    [Fact]
    public void A_turn_run_inside_the_given_state_is_the_copys_own() {
        Assert.Equal("Wall R", WallTurns.Ran(Bell, "Wall R"));
        Assert.Equal("Wall L", WallTurns.Ran(Bell, "Wall L"));
        Assert.Null(WallTurns.Ran(Bell, "Bounce")); // it only landed
        Assert.Null(WallTurns.Ran(Bell, null));
        Assert.Null(WallTurns.Ran(-1, "Wall R")); // not a Widow's bell
        Assert.Null(Turn(11.3f, -11.3f, 67.2f, own: WallTurns.Ran(Bell, "Wall R"), since: 0f)); // rung once
    }

    [Fact]
    public void Two_real_turns_close_together_both_ring() {
        Assert.Equal("Wall L", Turn(-11.3f, 11.3f, 37.8f, own: WallTurns.Ran(Bell, "Wall R"), since: 0.1f)); // the other wall
        Assert.Equal("Wall R", Turn(11.3f, -11.3f, 67.2f, own: "Wall R", since: 0.3f)); // the same wall, past MaxHold
    }

    // 0.7 sounds B (NOTES 2362): the host's bell turned and landed 5 to 7 frames later; the copy had landed by itself first
    private static string? Rung(float lastVx, float vx, float x, float y = 8.15f, string copy = "End Pause",
        string host = "Air", string? own = "End Pause", float since = 0.008f) =>
        WallTurns.Rung(Bell, copy, host, lastVx, vx, x, y, 37.7f, 67.3f, 7.5f, own, since);

    [Fact]
    public void A_copy_that_landed_by_itself_rings_the_turn_the_update_shows() {
        Assert.Equal("Wall L", Rung(-1.3f, 1.3f, 37.8f)); // measure/sb-wallturn-print's miss
        Assert.Equal("Wall R", Rung(11.3f, -11.3f, 66.97f));
        // (NOTES 2724) the host's bell turned and landed in the next frame, so its update already shows it landed, under
        // the ground line (2026-12-11_125743-sweep, Ptn All: Wall L at y 7.40, End Pause at x 37.83, y 6.78)
        Assert.Equal("Wall L", Rung(-1.5f, 1.5f, 37.83f, y: 6.78f, host: "End Pause"));
        // the copy still flew when that update came, and was given the landing (the corner leg, run 2026-12-11_215618-pair2)
        Assert.Equal("Wall L", Rung(-1.5f, 1.5f, 37.83f, y: 6.78f, host: "End Pause", own: null, since: float.PositiveInfinity));
        Assert.Equal("Wall L", Rung(-1.5f, 1.5f, 37.83f, y: 6.78f, host: "End Pause", own: "End Pause", since: 1f));
        Assert.Null(Rung(-1.5f, 1.5f, 37.83f, y: 6.78f, host: "End Pause", own: "Wall L", since: 0.05f)); // it turned there
        // (NOTES 2724) the host's bell still in Air but under the ground line (run 2026-12-11_221250-pair2)
        Assert.Equal("Wall R", Rung(11.31f, -11.31f, 66.97f, y: 6.91f, own: "End Pause", since: 0.009f));
        Assert.Equal("Wall L", Rung(-11.31f, 11.31f, 38.03f, y: 6.91f, own: null, since: float.PositiveInfinity));
        Assert.Null(Rung(-11.31f, 11.31f, 38.03f, y: 6.91f, own: "Wall L", since: 0.01f)); // it turned there
    }

    [Fact]
    public void Not_rung_by_a_flying_copy_an_old_landing_or_no_fresh_turn() {
        Assert.Null(Rung(-1.3f, 1.3f, 37.8f, copy: "Air")); // a flying copy turns (Turn)
        Assert.Null(Rung(-1.3f, 1.3f, 37.8f, since: 1f)); // landed long before: not this turn's
        Assert.Null(Rung(-1.3f, 1.3f, 37.8f, own: "Wall L")); // its own FSM turned there
        Assert.Null(Rung(-1.3f, 1.3f, 37.8f, host: "Launch Air")); // the host's bell in another state
        Assert.Null(Rung(-1.5f, -1.5f, 37.83f, y: 6.78f, host: "End Pause")); // landed at the wall without a turn
        Assert.Null(Rung(1.3f, 1.3f, 37.8f)); // no flip
        Assert.Null(Rung(-1.3f, 1.3f, 45f)); // away from the walls
        Assert.Null(Rung(float.NaN, 1.3f, 37.8f)); // its first update
    }

    [Fact]
    public void A_place_given_to_a_widow_bell_is_the_follows_and_no_turn_of_its_own() {
        // (0.7 hits, NOTES 2688) put from x 37.996 to the host's 38.195 going left, read as Wall L (2026-12-17_110454)
        Assert.True(WallTurns.NotesPlace(WallTurns.Row("Spinner AtkBell(Clone)", "Control")));
        Assert.False(WallTurns.NotesPlace(WallTurns.Row("BoneBeast AtkBell L", "Control"))); // as it was
    }
}
