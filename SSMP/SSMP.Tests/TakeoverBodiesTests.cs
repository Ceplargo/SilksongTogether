using System.Collections.Generic;
using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class TakeoverBodiesTests {
    // Hornet 1: her Wake state turns her dynamic, which a takeover into a later state skips
    [Fact]
    public void An_original_with_a_solid_collider_is_made_dynamic() => Assert.True(TakeoverBodies.MakesDynamic(true, true));

    // Ant_05b's Wave 5 Bone Hunter Child, hidden for its wave: made dynamic it fell through the floor (takeover_arena)
    [Fact]
    public void An_original_with_gravity_and_no_solid_collider_is_made_kinematic() =>
        Assert.False(TakeoverBodies.MakesDynamic(false, true));

    // a flyer with only trigger colliders cannot fall; kinematic it would lose the forces that move it
    [Fact]
    public void An_original_with_no_gravity_is_made_dynamic() => Assert.True(TakeoverBodies.MakesDynamic(false, false));

    // (0.7) Organ_01's Phantom, hidden in the friend's game since the load: her body box is her tk2d sprite's own, made
    // the first time the sprite sets a frame, so the taken-over original had no collider and stayed kinematic in the air
    [Fact]
    public void A_sprite_original_with_no_collider_builds_its_box_first() =>
        Assert.True(TakeoverBodies.BuildsSpriteBoxFirst(false, true));

    // Ant_05b's Wave 5 Bone Hunter Child: its box is there, switched off by its hiding states; left as 0.3.23 has it
    [Fact]
    public void An_original_with_a_collider_builds_nothing() =>
        Assert.False(TakeoverBodies.BuildsSpriteBoxFirst(true, true));

    [Fact]
    public void An_original_with_no_sprite_builds_nothing() =>
        Assert.False(TakeoverBodies.BuildsSpriteBoxFirst(false, false));

    // Room_CrowCourt_02's Dagger Juror's Control FSM (its dump), the states around its crowd wait; Crowd Start and
    // Summon Ready set it kinematic, Activate and Emerge Activate dynamic
    private static TakeoverBodies.State K(bool? kinematic, params string[] to) => new(kinematic, to);

    private static readonly Dictionary<string, TakeoverBodies.State> Juror = new() {
        ["Init"] = K(null, "Random Scale", "Spawn Ready", "Crowd Start", "Summon Set"),
        ["Random Scale"] = K(null, "Rest"),
        ["Rest"] = K(null, "Wake"),
        ["Wake"] = K(null, "Ground Idle"),
        ["Ground Idle"] = K(null, "Drop"),
        ["Drop"] = K(null, "Land"),
        ["Land"] = K(null, "Ground Idle"),
        ["Spawn Ready"] = K(true, "Swoop In"),
        ["Swoop In"] = K(null, "Activate"),
        ["Activate"] = K(false, "Set Flap"),
        ["Set Flap"] = K(null, "Flap"),
        ["Flap"] = K(null, "Land"),
        ["Crowd Start"] = K(true, "Crowd Init"),
        ["Crowd Init"] = K(null, "Crowd Init Pause"),
        ["Crowd Init Pause"] = K(null, "Roar End"),
        ["Roar End"] = K(null, "Crowd Idle"),
        ["Crowd Idle"] = K(null, "Roar Pause", "Battle Pause"),
        ["Roar Pause"] = K(null, "Roar"),
        ["Roar"] = K(null, "Idle Pause"),
        ["Idle Pause"] = K(null, "Roar End", "Emerge Pause"),
        ["Battle Pause"] = K(null, "Emerge Pause"),
        ["Emerge Pause"] = K(null, "Emerge"),
        ["Emerge"] = K(null, "Emerge Activate"),
        ["Emerge Activate"] = K(false, "Set Flap"),
        ["Summon Set"] = K(null, "Summon Ready"),
        ["Summon Ready"] = K(true, "Summon Pause"),
        ["Summon Pause"] = K(null, "Summon Pos"),
        ["Summon Pos"] = K(null, "Swoop In"),
        ["Head Bonk"] = K(null, "Ground Idle"),
    };

    private static readonly string[] JurorGlobals = ["Death", "Flap Up", "Head Bonk", "Leave"];

    private static bool Held(string state) => TakeoverBodies.HeldByWayIn(state, "Init", JurorGlobals, Juror);

    // the three crowd jurors fell out of Room_CrowCourt_02 (the takeover pass, 2026-11-16)
    [Fact]
    public void Crowd_init_is_held_by_crowd_start() => Assert.True(Held("Crowd Init"));

    // through a loop (Roar End, Crowd Idle, Idle Pause) back to Crowd Start
    [Fact]
    public void A_crowd_loop_is_held() => Assert.True(Held("Roar"));

    [Fact]
    public void After_a_dynamic_setter_it_is_not_held() => Assert.False(Held("Flap"));

    // Ground Idle is reached from Init with no setter between (Rest, Wake): the body as the room placed it
    [Fact]
    public void A_way_from_the_start_state_with_no_setter_is_not_held() => Assert.False(Held("Ground Idle"));

    [Fact]
    public void A_state_that_sets_it_itself_is_left_to_itself() => Assert.False(Held("Summon Ready"));

    [Fact]
    public void A_global_target_is_not_held() => Assert.False(Held("Head Bonk"));

    // (coop, 0.4) Greymoor_16's Mite Trap's Control FSM (its dump): Activated, Already Sprung and Snap 1 set it dynamic.
    // Taken over sprung it came out kinematic (its solid is on its child Phys) and a hit sent it through the ceiling.
    private static readonly Dictionary<string, TakeoverBodies.State> Trap = new() {
        ["Init"] = K(null, "Check"),
        ["Check"] = K(null, "Activated", "Idle", "Already Sprung"),
        ["Activated"] = K(false, "Sprung"),
        ["Idle"] = K(null, "Gleam", "Mite?", "Antic"),
        ["Gleam"] = K(null, "Idle"),
        ["Antic"] = K(null, "Hero?"),
        ["Snap 1"] = K(false, "Snap 2"),
        ["Snap 2"] = K(null, "Snap 3"),
        ["Snap 3"] = K(null, "End"),
        ["End"] = K(null, "Hero End", "Sprung"),
        ["Sprung"] = K(null, "Tink L", "Tink R", "Tink D", "Tink U"),
        ["Tink L"] = K(null, "Tinked"),
        ["Tinked"] = K(null, "Sprung"),
        ["Tink R"] = K(null, "Tinked"),
        ["Tink D"] = K(null, "Tinked"),
        ["Tink U"] = K(null, "Tinked"),
        ["Mite?"] = K(null, "Antic", "Snap Mite", "Cancel"),
        ["Snap Mite"] = K(null, "Antic Q"),
        ["Already Sprung"] = K(false, "Sprung"),
        ["Cancel"] = K(null, "Idle"),
        ["Hero?"] = K(null, "Hero", "Snap 1"),
        ["Hero"] = K(null, "Snap 1", "No Hero"),
        ["Hero End"] = K(null, "Hero End Release"),
        ["Hero End Release"] = K(null, "Sprung"),
        ["No Hero"] = K(null, "Snap 1"),
        ["Antic Q"] = K(null, "Hero?"),
    };

    private static bool Released(string state) => TakeoverBodies.ReleasedByWayIn(state, "Init", [], Trap);

    [Fact]
    public void A_sprung_trap_was_released_by_every_way_in() => Assert.True(Released("Sprung"));

    // through its tink loop (Tink U, Tinked) back to Sprung's setters
    [Fact]
    public void A_tinked_trap_was_released() => Assert.True(Released("Tinked"));

    // Idle is reached from Init with no setter between: the body as the room placed it (a hanging trap, Static)
    [Fact]
    public void A_way_from_the_start_state_with_no_setter_is_not_released() => Assert.False(Released("Idle"));

    [Fact]
    public void A_held_state_is_not_released() =>
        Assert.False(TakeoverBodies.ReleasedByWayIn("Crowd Init", "Init", JurorGlobals, Juror));

    [Fact]
    public void A_sprung_trap_is_not_held() => Assert.False(TakeoverBodies.HeldByWayIn("Sprung", "Init", [], Trap));

    [Fact]
    public void The_start_state_is_not_held() => Assert.False(Held("Init"));

    [Fact]
    public void An_unknown_state_is_not_held() => Assert.False(Held("Nowhere"));

    // (0.7) Ant_19's Beastfly: the lead turned his special death off, the hidden original kept the prefab's on
    [Fact]
    public void The_original_takes_the_copys_special_death_off() =>
        Assert.False(TakeoverBodies.SpecialDeathAfter(original: true, copy: false));

    [Fact]
    public void The_original_takes_the_copys_special_death_on() =>
        Assert.True(TakeoverBodies.SpecialDeathAfter(original: false, copy: true));

    // (0.7 sounds A, NOTES 2097) the Conchflies' Driller A, kinematic in the lead's game since its last Drill In and held
    // against terrain (7) in Air Antic1 D: today's rules made the original dynamic (no gravity), the walls pushed it onto
    // a ledge, and its Fly D never reached the drill floor (11 stands in 21)
    [Fact]
    public void The_original_takes_the_leads_kinematic_body() =>
        Assert.Equal(TakeoverBodies.BodyKind.Kinematic, TakeoverBodies.BodyAtTakeover(lead: TakeoverBodies.BodyKind.Kinematic, todays: TakeoverBodies.BodyKind.Dynamic));

    // the fight's first dive: the scene's own dynamic body, which the lead's game sent
    [Fact]
    public void The_original_takes_the_leads_dynamic_body() =>
        Assert.Equal(TakeoverBodies.BodyKind.Dynamic, TakeoverBodies.BodyAtTakeover(lead: TakeoverBodies.BodyKind.Dynamic, todays: TakeoverBodies.BodyKind.Kinematic));

    // Greymoor_16's waiting Mite Traps hang as Static bodies: sent as "not kinematic", they came out of a takeover
    // dynamic and were let go (takeover_rooms, 2026-12-16)
    [Fact]
    public void The_original_stays_static_as_the_leads() =>
        Assert.Equal(TakeoverBodies.BodyKind.Static, TakeoverBodies.BodyAtTakeover(lead: TakeoverBodies.BodyKind.Static,
            todays: TakeoverBodies.BodyKind.Kinematic));

    // a trap that springs goes from Static to dynamic: both "not kinematic", the change is still sent
    [Fact]
    public void A_static_body_let_go_is_sent() =>
        Assert.Equal<(TakeoverBodies.BodyKind, float)?>((TakeoverBodies.BodyKind.Dynamic, 1f), TakeoverBodies.BodyToSend(
            TakeoverBodies.BodyKind.Dynamic, 1f, sentBody: TakeoverBodies.BodyKind.Static, sentGravity: 1f, sinceLast: 0.1f));

    // no value came from the lead: today's rules decide, as before
    [Fact]
    public void With_no_lead_value_todays_rules_decide() {
        Assert.Equal(TakeoverBodies.BodyKind.Kinematic, TakeoverBodies.BodyAtTakeover(lead: null, todays: TakeoverBodies.BodyKind.Kinematic));
        Assert.Equal(TakeoverBodies.BodyKind.Dynamic, TakeoverBodies.BodyAtTakeover(lead: null, todays: TakeoverBodies.BodyKind.Dynamic));
    }

    // (0.7 sounds A, NOTES 2153) the lead's gravity, sent with its body type: Moorwing's root g0.35 in the lead's game,
    // g0 on the original; the Skull King's g3 there, g2 here
    [Fact]
    public void The_original_takes_the_leads_gravity() {
        Assert.Equal(0.35f, TakeoverBodies.GravityAtTakeover(lead: 0.35f, todays: 0f));
        Assert.Equal(3f, TakeoverBodies.GravityAtTakeover(lead: 3f, todays: 2f));
    }

    [Fact]
    public void With_no_lead_gravity_the_original_keeps_its_own() =>
        Assert.Equal(2f, TakeoverBodies.GravityAtTakeover(lead: null, todays: 2f));

    // (0.7 sounds A, NOTES 2175) the lead's sends: the Skull King's gravity ramps every frame (461 sends in one row, 55 a
    // second); a body type goes at once, a gravity change at most every GravitySendGapS
    [Fact]
    public void The_first_body_goes_at_once() =>
        Assert.Equal<(TakeoverBodies.BodyKind, float)?>((TakeoverBodies.BodyKind.Kinematic, 2f), TakeoverBodies.BodyToSend(TakeoverBodies.BodyKind.Kinematic, 2f, sentBody: null, sentGravity: 0f, sinceLast: 0f));

    [Fact]
    public void A_gravity_change_inside_a_gap_waits_and_its_newest_value_goes_at_the_gaps_end() {
        Assert.Null(TakeoverBodies.BodyToSend(TakeoverBodies.BodyKind.Dynamic, 1.2f, sentBody: TakeoverBodies.BodyKind.Dynamic, sentGravity: 0.5f, sinceLast: 0.2f));
        Assert.Equal<(TakeoverBodies.BodyKind, float)?>((TakeoverBodies.BodyKind.Dynamic, 2.9f), TakeoverBodies.BodyToSend(TakeoverBodies.BodyKind.Dynamic, 2.9f, sentBody: TakeoverBodies.BodyKind.Dynamic, sentGravity: 0.5f,
            sinceLast: TakeoverBodies.GravitySendGapS));
    }

    [Fact]
    public void The_last_gravity_rides_with_a_body_type_send() =>
        Assert.Equal<(TakeoverBodies.BodyKind, float)?>((TakeoverBodies.BodyKind.Kinematic, 1.2f), TakeoverBodies.BodyToSend(TakeoverBodies.BodyKind.Kinematic, 1.2f, sentBody: TakeoverBodies.BodyKind.Dynamic, sentGravity: 0.5f,
            sinceLast: 0.01f));

    // (NOTES 1999) the Skull King's case 4: the lead leaves inside a gap after his ramp; its newest gravity goes at once
    [Fact]
    public void A_leaving_lead_sends_its_newest_gravity_at_once() =>
        Assert.Equal<(TakeoverBodies.BodyKind, float)?>((TakeoverBodies.BodyKind.Dynamic, 3.05f), TakeoverBodies.BodyToSend(TakeoverBodies.BodyKind.Dynamic, 3.05f, sentBody: TakeoverBodies.BodyKind.Dynamic,
            sentGravity: 2.4f, sinceLast: 0.1f, leaving: true));

    [Fact]
    public void No_change_sends_nothing() =>
        Assert.Null(TakeoverBodies.BodyToSend(TakeoverBodies.BodyKind.Kinematic, 2f, sentBody: TakeoverBodies.BodyKind.Kinematic, sentGravity: 2f, sinceLast: 9f));
}
