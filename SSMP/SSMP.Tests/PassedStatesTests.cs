using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class PassedStatesTests {
    [Fact]
    public void A_projectile_already_flying_is_not_given_launch_again() {
        // (0.7 sounds B) its own Launch went to Fly a frame before the host's Launch came: Fly again started its loop twice
        Assert.True(PassedStates.Passed("Projectile", "Control", "Launch", "Fly"));
    }

    [Fact]
    public void A_dormant_projectile_and_other_states_are_given_as_sent() {
        Assert.False(PassedStates.Passed("Projectile", "Control", "Launch", "Dormant"));
        Assert.False(PassedStates.Passed("Projectile", "Control", "Fly", "Launch"));
        Assert.False(PassedStates.Passed("Projectile", "Control", "Dormant", "Fly"));
        Assert.False(PassedStates.Passed("Projectile", "Other", "Launch", "Fly"));
        Assert.False(PassedStates.Passed("Spinner AtkBell(Clone)", "Control", "Launch", "Fly"));
    }

    [Fact]
    public void A_fireball_already_fired_is_not_given_fire_start_again() {
        // (0.7.1 sounds B) at lag 50 one copy shot 25 ms after the host's, then again 81 ms later
        // (2026-12-21_173458-sweep-pair4)
        Assert.True(PassedStates.Passed("Wisp Fireball(Clone)", "Control", "Fire Start", "Fire"));
        Assert.False(PassedStates.Passed("Wisp Fireball(Clone)", "Control", "Fire Start", "Fire Antic"));
        Assert.False(PassedStates.Passed("Wisp Fireball(Clone)", "Control", "Fire", "Fire Start"));
    }

    [Fact]
    public void A_chefs_blob_already_falling_is_not_launched_again() {
        // (0.7.2, NOTES 3182) 20 of 203 copies went on to Fall themselves, then the host's Launch set them back
        Assert.True(PassedStates.Passed("Chef Maggot Blob(Clone)", "Control", "Launch", "Fall"));
        Assert.False(PassedStates.Passed("Chef Maggot Blob(Clone)", "Control", "Launch", "Launch Pause"));
        Assert.False(PassedStates.Passed("Chef Maggot Blob(Clone)", "Control", "Fall", "Launch"));
    }

    [Fact]
    public void A_barb_already_broken_is_not_given_break_again() {
        // (0.7 sounds A) its own Break Antic went Break, Break End; the host's Break came 0.09 s later and broke it again:
        // its two break sounds twice (2026-12-09_132919-sweep's state log, Trapper Barb Trap (4))
        Assert.True(PassedStates.Passed("Trapper Barb Trap (4)", "Control", "Break", "Break End"));
        Assert.True(PassedStates.Passed("Trapper Barb Trap", "Control", "Break", "Break End"));
        Assert.True(PassedStates.Passed("Intro Barb LB", "Control", "Break", "Break End"));
    }

    [Fact]
    public void A_barb_already_spreading_goes_to_its_second_stage_by_itself() {
        // (0.7 sounds B) Expand 1 ends on its animation's event. Given Expand 2 before it, the event came inside Expand 2 and
        // ended its 1 s at once: the barb shook, and at times broke, twice (2026-12-09_134043-sweep, Trapper Barb Trap (13))
        Assert.True(PassedStates.Passed("Trapper Barb Trap (13)", "Control", "Expand 2", "Expand 1"));
        Assert.True(PassedStates.Passed("Intro Barb LC", "Control", "Expand 2", "Expand 1"));
        // and not back to Expand 1 from there: its rise sound twice
        Assert.True(PassedStates.Passed("Trapper Barb Trap", "Control", "Expand 1", "Expand 2"));
        Assert.True(PassedStates.Passed("Intro Barb LC", "Control", "Expand 1", "Expand 2"));
    }

    [Fact]
    public void A_barb_behind_is_given_its_spread_as_sent() {
        Assert.False(PassedStates.Passed("Trapper Barb Trap", "Control", "Expand 1", "Antic"));
        Assert.False(PassedStates.Passed("Trapper Barb Trap", "Control", "Expand 2", "Antic"));
        Assert.False(PassedStates.Passed("Trapper Barb Trap", "Control", "Expand 3", "Expand 1"));
        Assert.False(PassedStates.Passed("Trapper Barb Trap", "Control", "Break", "Expand 2"));
        Assert.False(PassedStates.Passed("Trapper Barb Trap", "Other", "Expand 2", "Expand 1"));
    }

    [Fact]
    public void A_barb_not_yet_broken_and_the_projectile_by_its_whole_name() {
        Assert.False(PassedStates.Passed("Trapper Barb Trap (4)", "Control", "Break", "Break Antic"));
        Assert.False(PassedStates.Passed("Trapper Barb Trap (4)", "Control", "Break", "Dormant"));
        Assert.False(PassedStates.Passed("Trapper Barb Trap (4)", "Control", "Break End", "Break"));
        Assert.False(PassedStates.Passed("Trapper Barb Trap (4)", "Other", "Break", "Break End"));
        Assert.False(PassedStates.Passed("Projectile (1)", "Control", "Launch", "Fly"));
    }
}
