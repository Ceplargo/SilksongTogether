using System.Globalization;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.7 hits: a player whose game does not run the room walked through a waiting Mite Trap unharmed (probe_trap_walk).
public class MiteTrapsTests {
    [Fact]
    public void Only_a_game_that_does_not_run_the_trap_tells() {
        Assert.True(MiteTraps.Tells(runs: false, dead: false, hazardDeath: false, respawning: false, transitioning: false));
        Assert.False(MiteTraps.Tells(runs: true, dead: false, hazardDeath: false, respawning: false, transitioning: false));
    }

    [Theory]
    [InlineData(true, false, false, false)]  // dead
    [InlineData(false, true, false, false)]  // dying on a hazard
    [InlineData(false, false, true, false)]  // respawning from one
    [InlineData(false, false, false, true)]  // between rooms
    public void A_hero_down_or_between_rooms_springs_nothing(bool dead, bool hazard, bool respawning, bool transitioning) =>
        Assert.False(MiteTraps.Tells(false, dead, hazard, respawning, transitioning));

    [Fact]
    public void Only_the_waiting_trap_at_the_told_place_springs() {
        Assert.True(MiteTraps.Springs(true, "Idle", true, 0.2f, -0.3f));
        Assert.False(MiteTraps.Springs(true, "Idle", true, 14f, 0f));   // Greymoor_16's next trap along
        Assert.False(MiteTraps.Springs(true, "Sprung", true, 0f, 0f));
        Assert.False(MiteTraps.Springs(true, "Antic", true, 0f, 0f));  // both players stepped in at once
        Assert.False(MiteTraps.Springs(true, null, true, 0f, 0f));
        Assert.False(MiteTraps.Springs(false, "Idle", true, 0f, 0f));   // another follower's copy
        Assert.False(MiteTraps.Springs(true, "Idle", false, 0f, 0f));  // another set's trap, close by in the maze
    }

    [Fact]
    public void A_place_reads_back_in_any_culture() {
        var before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal((99.39f, -20.95f, "Level Set (4)/Mite Trap"),
                MiteTraps.Parse(MiteTraps.Text(99.39f, -20.95f, "Level Set (4)/Mite Trap")));
        } finally {
            CultureInfo.CurrentCulture = before;
        }

        Assert.Null(MiteTraps.Parse("99.39|-20.95"));
        Assert.Null(MiteTraps.Parse("a|b|Mite Trap"));
    }

    [Fact]
    public void A_picked_trap_has_one_path_in_the_game_that_moved_it_and_in_the_one_that_did_not() {
        Assert.Equal(MiteTraps.Shared("Mite Trap"), MiteTraps.Shared("Mist Maze Controller/Trap Sets/Mite Trap"));
        Assert.Equal(MiteTraps.Shared("Level Set (10)/Mite Trap"),
            MiteTraps.Shared("Mist Maze Controller (1)/Trap Sets/Level Set (10)/Mite Trap"));
        Assert.NotEqual(MiteTraps.Shared("Level Set (2)/Mite Trap"),
            MiteTraps.Shared("Mist Maze Controller/Trap Sets/Level Set (10)/Mite Trap"));
        Assert.Equal("Black Thread States/Normal World/Mite Trap",
            MiteTraps.Shared("Black Thread States/Normal World/Mite Trap"));
    }

    [Theory]
    [InlineData(true, 0.05f, 0f, false, true)]   // still in it as it snaps, as the game's own count reads it
    [InlineData(false, 0.05f, 0.02f, true, true)]  // out only because the snap put its trigger away
    [InlineData(false, 0.2f, 0.3f, true, true)]  // in for the trap's whole 0.15 s: alone it was held; the snap came late
    [InlineData(false, 0.2f, 0.3f, false, false)]  // that far on that the late snap misses: never pulled back
    [InlineData(false, 0.05f, 0.3f, true, false)]  // through before the 0.15 s: alone too the snap only hurts
    public void A_snap_holds_the_hero_the_trap_alone_would(bool inside, float stayed, float sinceOut, bool touched, bool held) =>
        Assert.Equal(held, MiteTraps.Catches(inside, stayed, sinceOut, touched));

    [Fact]
    public void A_held_hero_is_let_go_by_the_traps_release_after_its_time() {
        Assert.Equal(MiteTraps.Hold.Holds, MiteTraps.Next(0.5f, trapGone: false, down: false, leaving: false));
        Assert.Equal(MiteTraps.Hold.Releases, MiteTraps.Next(0.7f, trapGone: false, down: false, leaving: false));
    }

    [Theory]
    [InlineData(true, false, false)]  // the trap gone mid-hold (its room's host left, a lost connection)
    [InlineData(false, true, false)]  // the hero died in it
    [InlineData(false, false, true)]  // the hero on its way out of the room
    [InlineData(true, false, true)]
    public void A_held_hero_is_let_go_unhurt_when_the_hold_is_broken(bool trapGone, bool down, bool leaving) {
        Assert.Equal(MiteTraps.Hold.Breaks, MiteTraps.Next(0.1f, trapGone, down, leaving));
        Assert.Equal(MiteTraps.Hold.Breaks, MiteTraps.Next(0.7f, trapGone, down, leaving));
    }

    [Fact]
    public void A_trap_and_its_copy_are_known_by_name() {
        Assert.True(MiteTraps.IsTrap("Mite Trap (2)(Clone)"));
        Assert.False(MiteTraps.IsTrap("Mite (1)"));
    }
}
