using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class GivenStatesTests {
    [Fact]
    public void The_Widows_bells_End_Pause_is_entered_at_the_hosts_place() {
        // (0.7 sounds B) placed above its own line, the given End Pause rang, went back to Air and rang again
        Assert.True(GivenStates.PlacesFirst("Spinner AtkBell(Clone)", "Control", "End Pause"));
        Assert.False(GivenStates.PlacesFirst("Spinner AtkBell(Clone)", "Control", "Air"));
        Assert.False(GivenStates.PlacesFirst("BoneBeast AtkBell(Clone)", "Control", "End Pause"));
    }

    [Fact]
    public void A_dead_pirates_falling_cannon_blows_up_where_the_hosts_does() {
        // Bay_Armada, 2026-12-26_062050: its copy, 0.07 s behind in the fall, blew 2.4 units above
        Assert.True(GivenStates.PlacesFirst("Cannon", "Control", "Explode"));
        Assert.True(GivenStates.PlacesFirst("Cannonball", "Control", "Explode"));
        Assert.False(GivenStates.PlacesFirst("Cannon", "Control", "Air"));
        Assert.False(GivenStates.PlacesFirst("Bay Pirate Cannonball(Clone)", "Control", "Explode"));
    }

    [Fact]
    public void The_Bell_Beasts_bells_bounce_at_the_hosts_place() {
        // (0.7 sounds B) frozen as it fell, the copy went through First Bounce under the ground and its own In Air
        // landed it again at once (an extra Bounce impact)
        Assert.True(GivenStates.PlacesBefore("BoneBeast AtkBell L", "Control", "First Bounce"));
        Assert.True(GivenStates.PlacesBefore("BoneBeast AtkBell R", "Control", "Bounce"));
        Assert.False(GivenStates.PlacesBefore("BoneBeast AtkBell R", "Control", "In Air"));
        Assert.False(GivenStates.PlacesBefore("BoneBeast DropBell M2", "Control", "Bounce"));
        Assert.False(GivenStates.PlacesBefore("Spinner AtkBell(Clone)", "Control", "Bounce"));
    }

    [Fact]
    public void The_Widows_bell_leaves_End_Pause_for_Air_at_the_hosts_place() {
        // (0.7 sounds B) given End Pause and Air in one frame, its own Air took it back to End Pause: a second ring
        Assert.True(GivenStates.PlacesLeaving("Spinner AtkBell(Clone)", "Control", "End Pause", "Air"));
        Assert.False(GivenStates.PlacesLeaving("Spinner AtkBell(Clone)", "Control", "Fling Up", "Air"));
        Assert.False(GivenStates.PlacesLeaving("Spinner AtkBell(Clone)", "Control", "End Pause", "Wall L"));
        Assert.False(GivenStates.PlacesLeaving("BoneBeast AtkBell L", "Control", "End Pause", "Air"));
    }

    [Fact]
    public void A_fresh_bell_given_End_Pause_is_not_started_into_it_again() {
        // (0.7 sounds B) PlayMakerFSM.Start, not Started, entered the given End Pause again: a second ring
        Assert.True(GivenStates.MarksStarted("Spinner AtkBell(Clone)", "Control", "End Pause", false));
        Assert.False(GivenStates.MarksStarted("Spinner AtkBell(Clone)", "Control", "End Pause", true));
        Assert.False(GivenStates.MarksStarted("Spinner AtkBell(Clone)", "Control", "Air", false));
        Assert.False(GivenStates.MarksStarted("BoneBeast DropBell M2", "Control", "Bounce Air", false));
    }

    [Fact]
    public void A_re_dropped_boulder_enters_Drop_Antic_at_the_hosts_place() {
        // (0.7 hits) given Drop Antic where it had landed, its child slid from the floor and stayed one fall height low
        Assert.True(GivenStates.PlacesDrop("Bone_Boulder SK (2)", "Control", "Drop Antic"));
        Assert.True(GivenStates.PlacesDrop("Bone_Boulder SK", "Control", "Drop Antic"));
        Assert.False(GivenStates.PlacesDrop("Bone_Boulder SK (2)", "Control", "Drop"));
        Assert.False(GivenStates.PlacesDrop("Bone_Boulder SK (2)", "Behaviour", "Drop Antic"));
        Assert.False(GivenStates.PlacesDrop("Spinner AtkBell(Clone)", "Control", "Drop Antic"));
    }

    [Fact]
    public void A_placed_boulder_drop_puts_its_child_back_at_its_rest_place_first() {
        // (0.7 hits) a copy given Drop Antic from Break, past Dormant, slid its child from the last drop's place: 1.40 low
        Assert.Equal(("boulder", 0f, 1f), GivenStates.DropChild("Bone_Boulder SK (9)", "Control", "Drop Antic"));
        Assert.Null(GivenStates.DropChild("Bone_Boulder SK (9)", "Control", "Drop"));
        Assert.Null(GivenStates.DropChild("Spinner AtkBell(Clone)", "Control", "Drop Antic"));
    }

    [Fact]
    public void Lost_Laces_ground_tendril_enters_a_given_Antic_as_its_own_step_would() {
        // (0.7.1 hits) given from outside, the arena test's turn ran inside Antic, its 1 s Wait twice a frame: whip at 0.5 s
        Assert.True(GivenStates.EntersInside("Lost Lace Ground Tendril(Clone)", "Control", "Antic"));
        Assert.False(GivenStates.EntersInside("Lost Lace Ground Tendril(Clone)", "Control", "Attack"));
        Assert.False(GivenStates.EntersInside("Lost Lace Ground Tendril(Clone)", "Other", "Antic"));
        Assert.False(GivenStates.EntersInside("Spinner AtkBell(Clone)", "Control", "Antic"));
    }

    [Fact]
    public void A_brand_new_tendrils_FSM_is_started_before_it_is_given_Antic() {
        // (0.7.1 hits) unstarted, its arena test's event was handled twice and the tendril at the edge ended at once
        Assert.True(GivenStates.StartsFirst(started: false));
        Assert.False(GivenStates.StartsFirst(started: true));
    }
}
