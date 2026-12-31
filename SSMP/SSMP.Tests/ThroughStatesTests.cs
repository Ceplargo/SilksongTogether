using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B: the Bell Beast's DropBells rang in the other game in few drops (Sounds A's trace,
// 2026-12-07_130911-sweep): Give set Bounce Air from Air, skipping Bounce Up, the state that plays the impact
public class ThroughStatesTests {
    [Fact]
    public void A_drop_bell_given_bounce_air_from_air_goes_through_bounce_up() {
        Assert.Equal("Bounce Up", ThroughStates.Through("BoneBeast DropBell M2", "Control", "Air", "Bounce Air"));
        Assert.Equal("Bounce Up", ThroughStates.Through("BoneBeast DropBell L", "Control", "Air", "Bounce Air"));
    }

    // 0.7 looks: the copy's own Antic waits 1.25 s and the host's Air came after 1.17 to 1.24 s, so Drop, which plays Pt
    // Dust and Pt DustStart, was skipped in 14 of 14 drops (2026-12-16_203846-sweep)
    [Fact]
    public void A_drop_bell_given_air_from_antic_goes_through_drop() {
        Assert.Equal("Drop", ThroughStates.Through("BoneBeast DropBell M2", "Control", "Antic", "Air"));
        Assert.False(ThroughStates.Again("BoneBeast DropBell M2", "Control", "Antic", "Air"));
        Assert.Null(ThroughStates.Through("BoneBeast DropBell M2", "Control", "Tink R Min", "Air")); // back in its fall
    }

    [Fact]
    public void A_widow_bell_given_air_from_launch_air_goes_through_bounce() {
        // (NOTES 1574) her diagonal shots land Launch Air -LAND-> Bounce (the impact) -> Air in one frame
        Assert.Equal("Bounce", ThroughStates.Through("Spinner AtkBell(Clone)", "Control", "Launch Air", "Air"));
        Assert.Null(ThroughStates.Through("Spinner AtkBell(Clone)", "Control", "Fling Up", "Air"));
        Assert.Null(ThroughStates.Through("Spinner AtkBell(Clone)", "Control", "Launch Air", "End Pause"));
    }

    [Fact]
    public void A_widow_bell_given_launch_air_from_init_goes_through_launch() {
        // (0.7 hits, NOTES 2687) Launch starts Pt Dust: 3 of 8 diagonal shots' copies flew without it
        Assert.Equal("Launch", ThroughStates.Through("Spinner AtkBell(Clone)", "Control", "Init", "Launch Air"));
        Assert.Null(ThroughStates.Through("Spinner AtkBell(Clone)", "Control", "Launch L Min", "Launch Air"));
    }

    [Fact]
    public void An_atk_bell_given_in_air_from_launched_up_goes_through_first_bounce() {
        // (0.7 sounds B, page v) Launched Up -LAND-> First Bounce (bell_ball_bounce) -> In Air: given In Air above the
        // ground, the copy landed in In Air and played Bounce's impact in place of the first bounce
        Assert.Equal("First Bounce", ThroughStates.Through("BoneBeast AtkBell L", "Control", "Launched Up", "In Air"));
        Assert.False(ThroughStates.Again("BoneBeast AtkBell L", "Control", "Launched Up", "In Air"));
        Assert.Null(ThroughStates.Through("BoneBeast AtkBell L", "Control", "Bounce", "In Air"));
    }

    [Fact]
    public void An_atk_bell_given_bounce_from_launched_up_goes_through_first_bounce_and_is_given_bounce_again() {
        // (0.7 sounds B, page v) at lag one update held First Bounce, In Air and Bounce: the copy rang the impact alone
        Assert.Equal("First Bounce", ThroughStates.Through("BoneBeast AtkBell R", "Control", "Launched Up", "Bounce"));
        Assert.True(ThroughStates.Again("BoneBeast AtkBell R", "Control", "Launched Up", "Bounce"));
        Assert.Null(ThroughStates.Through("BoneBeast AtkBell R", "Control", "In Air", "Bounce"));
        Assert.False(ThroughStates.Again("BoneBeast DropBell M2", "Control", "Air", "Bounce Air"));
    }

    [Fact]
    public void An_ant_trapper_barb_given_set_from_throw_out_goes_through_set_effect() {
        // (0.7 sounds A, NOTES 1773) her barbs' Control: Throw Out waits 0.75 s, then Set Effect plays bone_crawler_spikes
        // and spawns its burst, and finishes into Set the same frame; the other game's copy, switched on late, was given
        // Set first: 1 of 24 played at lag 50 (2026-12-09_051053-sweep)
        Assert.Equal("Set Effect", ThroughStates.Through("Trapper Barb Trap (5)", "Control", "Throw Out", "Set"));
        Assert.Equal("Set Effect", ThroughStates.Through("Intro Barb LB", "Control", "Throw Out", "Set"));
        Assert.Null(ThroughStates.Through("Trapper Barb Trap (5)", "Control", "Dormant", "Set"));
        Assert.False(ThroughStates.Again("Trapper Barb Trap (5)", "Control", "Throw Out", "Set"));
    }

    [Fact]
    public void A_barb_that_lands_in_a_blast_plays_its_spikes_before_it_is_set_off() {
        // (0.7 sounds B) the host's Set lasted 0.01 s (a neighbour's blast), so its update named Antic while the copy was
        // still in Throw Out: no spikes sound there (2026-12-17_104403-sweep-pair2, Intro Barb RB)
        Assert.Equal("Set Effect", ThroughStates.Through("Intro Barb RB", "Control", "Throw Out", "Antic"));
        Assert.Equal("Set Effect", ThroughStates.Through("Trapper Barb Trap (5)", "Control", "Throw Out", "Antic"));
        Assert.True(ThroughStates.Again("Intro Barb RB", "Control", "Throw Out", "Antic"));
        Assert.True(ThroughStates.Again("Trapper Barb Trap (5)", "Control", "Throw Out", "Antic"));
        Assert.Null(ThroughStates.Through("Intro Barb RB", "Control", "Set", "Antic"));
    }

    [Fact]
    public void An_ant_trapper_ground_spike_given_antic_or_spikes_up_goes_through_its_sound_state_from_anywhere() {
        // (NOTES 1773) her Spike Traps' Control: L, M or R -> Antic Sfx (bone_worm_antic_1) -> Antic (0.75 s) -> Attack Sfx
        // (spike_trap_new_spikes_rise) -> Spikes Up; the other game's copy ran its own random Trap Pause and was given
        // Antic or Spikes Up from another state: 2 of 4 antics and 1 of 4 rises missing at lag 50 (2026-12-09_045953-sweep)
        Assert.Equal("Antic Sfx", ThroughStates.Through("Trapper Boss Spike (1)", "Control", "Trap Pause", "Antic"));
        Assert.Equal("Antic Sfx", ThroughStates.Through("Trapper Boss Spike (1)", "Control", "M", "Antic"));
        Assert.Equal("Attack Sfx", ThroughStates.Through("Trapper Boss Spike (1)", "Control", "Antic", "Spikes Up"));
        Assert.Equal("Attack Sfx", ThroughStates.Through("Trapper Boss Spike (1)", "Control", "Trap Pause", "Spikes Up"));
        Assert.Null(ThroughStates.Through("Trapper Boss Spike (1)", "Control", "Spikes Up", "Retract"));
        // only the one whose Play Sfx is set in the host's game plays: the other two went through and rang here
        // (2026-12-09_052749-sweep: 4 antics against the host's 2)
        Assert.Null(ThroughStates.Through("Trapper Boss Spike", "Control", "M", "Antic"));
        Assert.Null(ThroughStates.Through("Trapper Boss Spike (2)", "Control", "Antic", "Spikes Up"));
    }

    [Fact]
    public void The_second_sentinels_shot_goes_through_its_wall_hit() {
        // (0.7.1 sounds B, S24) its Control: Fly, then Floor?, then Wall End (song_knight_white_projectile_impact and a
        // Small Shake), then End, all in one frame. The copy given End from Fly played neither (2026-12-19_034326-sweep)
        Assert.Equal("Wall End", ThroughStates.Through("Song Knight Projectile", "Control", "Fly", "End"));
        Assert.False(ThroughStates.Again("Song Knight Projectile", "Control", "Fly", "End"));
        // a shot that ends in the air has no wall burst out; every other row goes by the host's state alone
        Assert.Equal("Wall Break Effect", ThroughStates.Proof("Song Knight Projectile(Clone)", "Wall End"));
        Assert.Null(ThroughStates.Proof("Song Knight Projectile(Clone)", null));
        Assert.Null(ThroughStates.Proof("BoneBeast DropBell(Clone)", "Bounce Up"));
        Assert.Null(ThroughStates.Proof("BoneBeast DropBell(Clone)", "Drop"));
        Assert.Null(ThroughStates.Proof("BoneBeast AtkBell(Clone)", "First Bounce"));
        Assert.Null(ThroughStates.Proof("Spinner AtkBell(Clone)", "Bounce"));
        Assert.Null(ThroughStates.Proof("Spinner AtkBell(Clone)", "Launch"));
        Assert.Null(ThroughStates.Proof("Trapper Barb Trap(Clone)", "Set Effect"));
        Assert.Null(ThroughStates.Proof("Intro Barb", "Set Effect"));
        Assert.Null(ThroughStates.Proof("Trapper Boss Spike (1)", "Antic Sfx"));
        Assert.Null(ThroughStates.Proof("Trapper Boss Spike (1)", "Attack Sfx"));
        Assert.Null(ThroughStates.Through("Song Knight Projectile", "Control", "End", "Recycle"));
        Assert.Null(ThroughStates.Through("Song Knight Projectile", "Control", "Wall End", "End")); // its own hit played it
    }

    [Fact]
    public void Every_other_state_change_is_set_straight() {
        Assert.Null(ThroughStates.Through("BoneBeast DropBell M2", "Control", "Antic", "Bounce Air")); // not from Air
        Assert.Null(ThroughStates.Through("BoneBeast DropBell M2", "Control", "Air", "Submerge"));
        Assert.Null(ThroughStates.Through("BoneBeast AtkBell L", "Control", "Air", "Bounce Air")); // not its states
        Assert.Null(ThroughStates.Through("BoneBeast DropBell M2", "Other", "Air", "Bounce Air"));
    }

    // 0.7.1 looks: three bombs whose throw was lost flew without their loop (2026-12-20_030041-sweep-pair2)
    [Theory]
    [InlineData("Trobbio Bomb(Clone)", "Air")]
    [InlineData("Trobbio Bomb(Clone)", "Floor")]
    [InlineData("Trobbio Cross Bomb(Clone)", "Air")]
    [InlineData("Trobbio Cross Bomb(Clone)", "Wall L")]
    public void A_bomb_made_late_goes_through_fling(string bomb, string state) {
        Assert.Equal("Fling", ThroughStates.Through(bomb, "Control", "Init", state));
        Assert.Null(ThroughStates.Through(bomb, "Control", "Floor", state)); // already flying: not its loop again
    }

    [Fact]
    public void A_bomb_made_late_that_has_armed_flies_no_more() =>
        Assert.Null(ThroughStates.Through("Trobbio Bomb(Clone)", "Control", "Init", "Antic"));

    // 0.7.1 hits: thrown beside a wall, its update named Wall Bump and the copy flew without its damage
    // (2026-12-23_082822 and _083132-sweep-pair2)
    [Theory]
    [InlineData("Chef Maggot Blob(Clone)", "Wall Bump")]
    [InlineData("Chef Maggot Blob High(Clone)", "Fall")]
    public void A_maggot_blob_still_waiting_goes_through_launch(string blob, string state) {
        Assert.Equal("Launch", ThroughStates.Through(blob, "Control", "Launch Pause", state));
        Assert.True(ThroughStates.Again(blob, "Control", "Launch Pause", state));
        Assert.Null(ThroughStates.Through(blob, "Control", "Launch", state)); // already launched: not its sound again
    }

    // 0.7.4: Groal's Muckmen's stakes stuck in the ground without their sound, shake and new layer in the other game, 5 of 7
    // landings (2026-12-29_085222-sweep, _090558-sweep-pair2): Stick lasts one frame, so the update names Stuck
    [Fact]
    public void A_stake_that_sticks_lands_in_every_game() {
        Assert.Equal("Stick", ThroughStates.Through("Swamp Stake Projectile(Clone)", "Control", "Fly", "Stuck"));
        Assert.Null(ThroughStates.Through("Swamp Stake Projectile(Clone)", "Control", "Stick", "Stuck")); // its own landing
        Assert.False(ThroughStates.Again("Swamp Stake Projectile(Clone)", "Control", "Fly", "Stuck"));
    }

    // its snap picks at random whether it breaks: the host's pick is given again by the next update
    [Fact]
    public void A_stuck_stake_that_snaps_breaks_with_its_sound() {
        Assert.Equal("Insta Break?", ThroughStates.Through("Swamp Stake Projectile(Clone)", "Control", "Stuck", "Broken Cleanup"));
        Assert.True(ThroughStates.Again("Swamp Stake Projectile(Clone)", "Control", "Stuck", "Broken Cleanup"));
        Assert.Null(ThroughStates.Through("Swamp Stake Projectile(Clone)", "Control", "Cleanup", "Broken Cleanup"));
        // the plain end it picks as often went silent in 6 of 14 snaps (2026-12-29_124122-pair2, _125428-pair4)
        Assert.Equal("Insta Break?", ThroughStates.Through("Swamp Stake Projectile(Clone)", "Control", "Stuck", "Cleanup"));
        Assert.True(ThroughStates.Again("Swamp Stake Projectile(Clone)", "Control", "Stuck", "Cleanup"));
        Assert.Null(ThroughStates.Through("Swamp Stake Projectile(Clone)", "Control", "Broken Cleanup", "Cleanup")); // its own snap
        // it ends so by itself too, silently: only a snap switches its Break Effect on
        Assert.Equal("Break Effect", ThroughStates.Proof("Swamp Stake Projectile(Clone)", "Insta Break?"));
        Assert.Null(ThroughStates.Proof("Swamp Stake Projectile(Clone)", "Stick"));
        Assert.Null(ThroughStates.Proof("Swamp Stake Projectile(Clone)", null));
    }

    [Theory]
    [InlineData("Pin Projectile(Clone)", "Control")]
    [InlineData("Pin Projectile Juror(Clone)", "Control")]
    [InlineData("Song Reed Pin Projectile(Clone)", "Javelin Control")]
    [InlineData("Bone Hunter Javelin(Clone)", "Javelin Control")]
    [InlineData("Bone Hunter Chief Javelin(Clone)", "Javelin Control")]
    public void A_stuck_pin_breaks_on_the_hosts_word(string pin, string fsm) {
        Assert.Equal("Break", ThroughStates.Through(pin, fsm, "Stick", "Deactivate"));
        Assert.Null(ThroughStates.Through(pin, fsm, "Fly", "Deactivate")); // it hit a player: gone without a break
    }

    [Fact]
    public void A_cannonball_that_burst_in_the_sea_splashes_in_every_game() {
        // Bay_Armada, 2026-12-26_062050: 3 of the host's 5 splashes missing, each copy given Explode from Air
        Assert.Equal("Water", ThroughStates.Through("Bay Pirate Cannonball(Clone)", "Control", "Air", "Explode"));
        Assert.Null(ThroughStates.Through("Bay Pirate Cannonball(Clone)", "Control", "Floor", "Explode"));
        Assert.True(ThroughStates.AtSeaOnly("Bay Pirate Cannonball(Clone)", "Water"));
        Assert.False(ThroughStates.AtSeaOnly("Bay Pirate Cannonball(Clone)", null));
        Assert.False(ThroughStates.AtSeaOnly("BoneBeast DropBell(Clone)", "Bounce Up"));
    }
}
