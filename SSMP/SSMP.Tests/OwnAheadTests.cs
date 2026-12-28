using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class OwnAheadTests {
    [Fact]
    public void A_boulder_broken_by_its_own_landing_is_ahead_of_the_hosts_drop() {
        // (0.7 looks) its own Break while the host's update still fell: the follow showed it again, then broke it again
        Assert.True(OwnAhead.Listed("Bone_Boulder SK (13)", "Control", "Break", "Drop"));
        Assert.True(OwnAhead.Listed("Bone_Boulder SK", "Control", "Break", "Drop"));
    }

    [Fact]
    public void A_lava_rock_blown_by_its_own_touch_is_ahead_of_the_hosts_drop() {
        // (0.7 sounds A) the Fourth Chorus's rock: its own Blow at the lava while the host's update still fell; the follow
        // put it back where the host's fell, its own FSM blew it a second time and the splash rang twice (235246)
        Assert.True(OwnAhead.Listed("SG Lava Rock (3)", "Control", "Blow", "Drop"));
        Assert.True(OwnAhead.Listed("SG Lava Rock", "Control", "Blow", "Drop"));
        // the host's own Blow ends it as before; a rock still falling in both games is placed as before
        Assert.False(OwnAhead.Listed("SG Lava Rock (3)", "Control", "Blow", "Blow"));
        Assert.False(OwnAhead.Listed("SG Lava Rock (3)", "Control", "Drop", "Drop"));
        Assert.False(OwnAhead.Listed("SG Lava Rock (3)", "Control", "Dormant", "Drop"));
    }

    // 0.7.1 looks (NOTES 3210): its own burst while the host's word was from the flight: the follow put its flight's parts
    // and speed back, and it burst again (4 to 10 of 10 of the Father of the Flame's, 33 of 61 of the Farmer Wisps')
    [Theory]
    [InlineData("Wisp Fireball(Clone)", "Explosion", true)]
    [InlineData("Wisp Fireball(Clone)", "Explosion Water", true)]
    [InlineData("Wisp Fireball Light(Clone)", "Explosion Min", true)]
    [InlineData("Wisp Fireball(Clone)", "Haze", false)]
    [InlineData("Bay Kelp Jelly Bomb(Clone)", "Explosion", true)]
    [InlineData("Bay Pirate Boss Cannonball(Clone)", "Explosion", true)] // 2 of 10 bursts without their hurt box (NOTES 3741)
    [InlineData("SG Lava Rock (3)", "Explosion", false)]
    public void A_wisp_fireballs_burst_is_its_explosion_part(string name, string part, bool blast) =>
        Assert.Equal(blast, OwnAhead.IsBlast(name, part));

    /// <summary>(0.7.3) Its burst by its own touch, then the host's word: the hurt box stayed on up to 0.12 s longer than the
    /// host's while the word turned its parts on too.</summary>
    [Theory]
    [InlineData("Bay Kelp Jelly Bomb(Clone)", true)]
    [InlineData("Bay Pirate Boss Cannonball(Clone)", true)]
    [InlineData("Wisp Fireball(Clone)", false)]
    public void The_hulks_bomb_plays_its_burst_by_its_own_animation(string name, bool own) =>
        Assert.Equal(own, ThrownCopies.OwnParts(name));

    [Fact]
    public void A_fireball_that_burst_first_is_ahead_until_the_hosts_word_shows_the_burst() {
        Assert.True(OwnAhead.Blew(true, false));
        Assert.False(OwnAhead.Blew(true, true));
        Assert.False(OwnAhead.Blew(false, true)); // the host's burst first: given as before
        Assert.False(OwnAhead.Blew(false, false));
    }

    [Fact]
    public void Other_states_objects_and_fsms_are_followed_as_before() {
        Assert.False(OwnAhead.Listed("Bone_Boulder SK (13)", "Control", "Break", "Break"));  // the host's word reached it
        Assert.False(OwnAhead.Listed("Bone_Boulder SK (13)", "Control", "Drop", "Drop"));
        Assert.False(OwnAhead.Listed("Bone_Boulder SK (13)", "Control", "Reset", "Drop"));
        Assert.False(OwnAhead.Listed("Bone_Boulder SK (13)", "Control", "Break", "Drop Antic"));
        Assert.False(OwnAhead.Listed("Bone_Boulder SK (13)", "Other", "Break", "Drop"));
        Assert.False(OwnAhead.Listed("Trapper Barb Trap (4)", "Control", "Break", "Drop"));
    }

    [Fact]
    public void A_copy_keeps_its_own_state_at_most_half_a_second() {
        Assert.True(OwnAhead.Keeps(0f));
        Assert.True(OwnAhead.Keeps(0.07f));  // the host's Break came 0.03 to 0.07 s after the copy's own
        Assert.True(OwnAhead.Keeps(OwnAhead.MaxHoldS));
        Assert.False(OwnAhead.Keeps(OwnAhead.MaxHoldS + 0.01f));
        Assert.False(OwnAhead.Keeps(-0.01f));
    }

    [Fact]
    public void A_boulder_the_host_broke_rests_at_the_hosts_place() {
        // (0.7 hits) the host's Break on the Skull King's body: the copy placed there, not on down its fall
        Assert.True(OwnAhead.AtRest("Bone_Boulder SK (35)", "Control", "Break"));
        Assert.True(OwnAhead.AtRest("Bone_Boulder SK", "Control", "Break"));
    }

    [Fact]
    public void A_falling_boulder_and_other_objects_are_predicted_as_before() {
        Assert.False(OwnAhead.AtRest("Bone_Boulder SK (35)", "Control", "Drop"));
        Assert.False(OwnAhead.AtRest("Bone_Boulder SK (35)", "Other", "Break"));
        Assert.False(OwnAhead.AtRest("Barrel Rock", "Control", "Break"));
    }

    [Fact]
    public void A_boulder_stops_at_the_first_solid_in_its_way() {
        // (0.7 hits) the Skull King's boulder predicted on through him and broke on the floor below him
        Assert.True(OwnAhead.StopsAtSolids("Bone_Boulder SK (16)"));
        Assert.True(OwnAhead.StopsAtSolids("Bone_Boulder SK"));
    }

    [Fact]
    public void A_boulder_stops_on_the_boss_it_breaks_on() {
        // (0.7 hits) the Skull King's copy is outside its Terrain Detector's layers; his Boss tag is what it breaks on
        Assert.True(OwnAhead.StopsOn(false, "Boss"));
        Assert.True(OwnAhead.StopsOn(true, "Untagged"));
    }

    [Fact]
    public void A_boulder_passes_other_colliders_outside_its_layers() {
        Assert.False(OwnAhead.StopsOn(false, "Untagged"));
        Assert.False(OwnAhead.StopsOn(false, "Enemy"));
    }

    [Fact]
    public void A_boulder_with_a_solid_just_past_its_placed_spot_waits_there() {
        // (0.7 hits) the floor 0.2 past a 1.0 move: placed where it is, its speed none (Bone_15's 1.14 into the floor)
        Assert.True(OwnAhead.WaitsAhead(1.2f, 1.0f));
    }

    [Fact]
    public void A_boulder_with_a_solid_within_its_placed_move_is_placed_on_it() {
        Assert.False(OwnAhead.WaitsAhead(0.8f, 1.0f));
        Assert.False(OwnAhead.WaitsAhead(1.0f, 1.0f));
    }

    [Fact]
    public void Other_stage_copies_are_predicted_as_before() {
        Assert.False(OwnAhead.StopsAtSolids("DF Lava Rock"));  // the barrel rocks: StopsAtGround's own rule
        Assert.False(OwnAhead.StopsAtSolids("Censer Slam"));
    }
}
