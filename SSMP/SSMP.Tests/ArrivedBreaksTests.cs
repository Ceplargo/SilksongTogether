using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class ArrivedBreaksTests {
    private static ArrivedBreak? Of(string name, bool value, bool before, string[] events, string fsm = "Control") =>
        ArrivedBreaks.Of(name, fsm, value, before, events);

    // the host's copied hit broke Bone_07's deposit; the friend's, still in Idle, breaks as it arrives
    [Fact]
    public void An_arrived_break_breaks_an_idle_deposit() =>
        Assert.Equal(new ArrivedBreak("BREAK", null), Of("tool_metal_deposit", true, false, ["HIT", "BREAK"]));

    [Fact]
    public void A_deposit_already_broken_is_left() =>
        Assert.Null(Of("tool_metal_deposit", true, true, ["HIT", "BREAK"]));

    // a state that takes no BREAK (Hit Effects mid-hit takes one; Activated takes none): the variable alone
    [Fact]
    public void A_state_without_break_is_left() =>
        Assert.Null(Of("tool_metal_deposit", true, false, ["FINISHED"]));

    [Fact]
    public void An_arrived_unbroken_value_breaks_nothing() =>
        Assert.Null(Of("tool_metal_deposit", false, true, ["BREAK"]));

    // probe_chain_drop (2026-11-11_025520-pair2): BREAK in Idle is the chain slash's break, straight to Plat Fall,
    // skipping the landing's antic BossRule's trap follow gives it: left to that follow
    [Fact]
    public void An_arrived_break_leaves_the_chain_drop_platform() =>
        Assert.Null(Of("Chain Drop Platform", true, false, ["LAND", "BREAK"]));

    // Bone_01's Collapser Small: BREAK in Idle is its own sequence (Antic Type), as its trap follow sends it
    [Fact]
    public void An_arrived_break_breaks_an_idle_collapser() =>
        Assert.Equal(new ArrivedBreak("BREAK", null), Of("Collapser Small (1)", true, false, ["BREAK"]));

    // (0.3.23) Greymoor_22's One Way Wall (2): Idle takes hits only, each checking this game's hero range; an arrived
    // break moves it into Break, its last hit's state
    [Fact]
    public void An_arrived_break_breaks_an_idle_one_way_wall() =>
        Assert.Equal(new ArrivedBreak(null, "Break"), Of("One Way Wall (2)", true, false, ["NAIL HIT", "HEAVY"], "break_floor"));

    [Fact]
    public void A_one_way_wall_mid_hit_is_left() =>
        Assert.Null(Of("One Way Wall (2)", true, false, ["FINISHED"], "break_floor"));

    [Fact]
    public void A_one_way_wall_already_broken_is_left() =>
        Assert.Null(Of("One Way Wall (2)", true, true, ["NAIL HIT", "HEAVY"], "break_floor"));

    // Bone_01's Breakable Wall: Idle takes the game's own QUICK BREAK
    [Fact]
    public void An_arrived_break_quick_breaks_an_idle_breakable_wall() =>
        Assert.Equal(new ArrivedBreak("QUICK BREAK", null),
            Of("Breakable Wall", true, false, ["WALL BREAKER", "NEEDLE", "QUICK BREAK"], "breakable_wall_v2"));

    // (0.7.1) held for the last swing's copy and none came (its packet lost): the wall takes that hit itself, whose own
    // states play the hit, secret and break sounds
    [Fact]
    public void A_breakable_wall_whose_last_swing_never_came_takes_its_last_hit() =>
        Assert.Equal(new ArrivedBreak(null, "Hit Effects?", 1),
            ArrivedBreaks.Of("Breakable Wall", "breakable_wall_v2", true, false, ["WALL BREAKER", "NEEDLE", "QUICK BREAK"], held: true));

    // (0.7.1) the saved break can come before the copy of the last swing, whose own hit plays the wall's last sounds
    [Theory]
    [InlineData("Breakable Wall", "breakable_wall_v2", true, 0.5f)]
    [InlineData("Breakable Wall", "breakable_wall_v2", false, 0f)] // still walking in: broken at once
    [InlineData("One Way Wall (3)", "break_floor", true, 0.5f)]
    [InlineData("One Way Wall Crystal", "Control", true, 0.5f)]
    [InlineData("Shellwood Twig Wall", "Control", true, 0f)] // its break plays the same sounds either way
    [InlineData("tool_metal_deposit", "Control", true, 0f)]
    [InlineData("cog_lever_1", "Control", true, 0.5f)] // (0.7.3) far_hits: a cog lever's last hit has its sound and shake
    [InlineData("cog_lever_1", "Control", false, 0f)]
    public void Only_a_wall_whose_last_hit_has_sounds_of_its_own_waits_for_the_last_swing(string name, string fsm, bool entered, float expected) =>
        Assert.Equal(expected, ArrivedBreaks.HoldS(name, fsm, entered));

    // (0.4) Shellwood's Twig Walls: Idle takes hits, ACTIVATED (the load's) and the game's own DESTROY, which goes
    // PD Bool, Hit 4, End: the friend broke Shellwood_25's (2) with one copied hit lost, the host's stayed standing
    [Fact]
    public void An_arrived_break_destroys_an_idle_twig_wall() =>
        Assert.Equal(new ArrivedBreak("DESTROY", null), Of("Shellwood Twig Wall (2)", true, false, ["NAIL HIT", "DESTROY", "ACTIVATED"]));

    [Fact]
    public void A_twig_wall_mid_hit_is_left() =>
        Assert.Null(Of("Shellwood Twig Wall (2)", true, false, ["FINISHED"]));

    // (0.5, 5c B) Peak_04c's One Way Wall Crystal (Control): Idle takes DAMAGE only, and Check tests this game's own
    // hero range (else CANCEL); the friend broke it at lag 50 with one copied hit lost, the host's stayed standing
    [Fact]
    public void An_arrived_break_breaks_an_idle_crystal_wall() =>
        Assert.Equal(new ArrivedBreak(null, "Break"), Of("One Way Wall Crystal", true, false, ["DAMAGE"]));

    [Fact]
    public void A_crystal_wall_mid_hit_is_left() =>
        Assert.Null(Of("One Way Wall Crystal", true, false, ["FINISHED"]));

    [Fact]
    public void Another_objects_damage_is_left() =>
        Assert.Null(Of("Some Lamp", true, false, ["DAMAGE"]));

    [Fact]
    public void Another_objects_destroy_is_left() =>
        Assert.Null(Of("Some Lamp", true, false, ["NAIL HIT", "DESTROY"]));

    // (0.4.1) Greymoor_06's belltown_lever_drop_plat (its Drop FSM, no "Activated" bool): the doer's pogo dropped it,
    // the other game's load hid it in place (a test PC's jobs 143 and 144); its idle Drop takes the game's own DROP
    [Fact]
    public void An_arrived_drop_drops_an_idle_drop_platform() =>
        Assert.Equal(new ArrivedBreak("DROP", null), Of("belltown_lever_drop_plat", true, false, ["DROP"], "Drop"));

    [Fact]
    public void A_drop_platform_already_falling_is_left() =>
        Assert.Null(Of("belltown_lever_drop_plat", true, false, ["FINISHED"], "Drop"));

    [Fact]
    public void Another_objects_drop_is_left() =>
        Assert.Null(Of("Some Plat", true, false, ["DROP"], "Drop"));

    // (0.6 world A) Bone_12's Act 3 craft table (Ladybug Craft Pickup, its FSM "FSM"): the host crafted the Tool Pouch;
    // the friend's table, idle (it reads its saved value in Init only), stayed out, and the friend crafted a second
    // pouch there (probe_craft_pouch, ToolPouchUpgrades 2 in both games); an arrived craft takes it to its own Gone
    [Fact]
    public void An_arrived_craft_takes_an_idle_craft_table_away() =>
        Assert.Equal(new ArrivedBreak(null, "Gone"), Of("Ladybug Craft Pickup", true, false, ["INTERACT"], "FSM"));

    [Fact]
    public void A_craft_table_in_its_talk_is_left() =>
        Assert.Null(Of("Ladybug Craft Pickup", true, false, ["CONVO_END"], "FSM"));

    [Fact]
    public void Another_objects_interact_is_left() =>
        Assert.Null(Of("Some Bench", true, false, ["INTERACT"], "FSM"));

    // (0.6 world A) Shellwood_13's Bell Wall Tall (2) under lag 50 (1% loss): the host broke it, the copy's last swing
    // was lost, and the friend's, its value arrived, stayed standing. Its Control's Idle takes DAMAGE and BREAK, and
    // BREAK first checks this game's own hero range (Range Check 2, else CANCEL), so the arrived value enters Heavy
    // Break, the state a BREAK in range goes to: then the game's own Hit, Strike Effect, Break and Broken
    [Fact]
    public void An_arrived_break_breaks_an_idle_bell_wall() =>
        Assert.Equal(new ArrivedBreak(null, "Heavy Break"), Of("Bell Wall Tall (2)", true, false, ["DAMAGE", "FORCE DAMAGE", "BREAK"]));

    // the Coral Crust walls (Coral, Slab, Arborium: Mid, Small, Sphere, Tall) and Arborium_06's Crust Wall have the same
    // Control: Coral_26's Coral Crust Wall Tall stayed Idle in the other game when the doer's game alone broke it
    // (probe_bell_wall, both doers)
    [Theory]
    [InlineData("Coral Crust Wall Tall")]
    [InlineData("Coral Crust Wall Mid (12)")]
    [InlineData("Coral Crust Wall Sphere (3)")]
    [InlineData("Crust Wall")]
    public void An_arrived_break_breaks_an_idle_crust_wall(string name) =>
        Assert.Equal(new ArrivedBreak(null, "Heavy Break"), Of(name, true, false, ["DAMAGE", "FORCE DAMAGE", "BREAK"]));

    // mid-hit (Hit and Strike Effect take BREAK too, as does Broken): not now; tried again once it is back in Idle
    [Fact]
    public void A_bell_wall_mid_hit_is_left() =>
        Assert.Null(Of("Bell Wall Tall (2)", true, false, ["FINISHED", "BREAK"]));

    // (0.7.3) Bay_Island's three cog levers and the Citadel's: finished by one player alone, the other's stayed down, its
    // door machine or gate too (probe_arrived_doors, both doers): its hits count only with its own hero beside it
    [Theory]
    [InlineData("cog_lever_1")]
    [InlineData("cog_lever (1)")]
    public void An_arrived_value_finishes_a_cog_lever(string name) =>
        Assert.Equal(new ArrivedBreak(null, "Complete"), Of(name, true, false, ["LEVER HIT", "COMPLETE", "FINISHED"]));

    // Complete, Complete Pause, Complete Shake: it is finishing by itself
    [Fact]
    public void A_cog_lever_already_finishing_is_left() =>
        Assert.Null(Of("cog_lever_1", true, false, ["FINISHED"]));

    [Fact]
    public void An_arrived_value_opens_bay_islands_door() =>
        Assert.Equal(new ArrivedBreak(null, "Open"), Of("door_control", true, false, ["INTERACT", "MACHINE ACTIVATED"]));

    // Hero Press Button: this game's own player is pressing it
    [Fact]
    public void A_door_being_pressed_here_is_left() =>
        Assert.Null(Of("door_control", true, false, ["FINISHED"]));

    // (0.4) a break that arrives mid-hit (Belltown_basement_03's One Way Wall (4) under lag 50) is tried again till
    // the object is back in a state that takes it
    [Fact]
    public void A_new_break_waits() => Assert.True(ArrivedBreaks.Waits(true, false));

    [Fact]
    public void An_old_or_unbroken_value_does_not_wait() {
        Assert.False(ArrivedBreaks.Waits(true, true));
        Assert.False(ArrivedBreaks.Waits(false, false));
    }

    // (0.4, stage3c) Under_27's two "Shellwood Twig Wall (1)" (the root's and Group (1)'s) save under one id: the host
    // broke one, its swing copied broke the same one in the friend's game, and the friend's value arrived at the host's
    // other one, still in Idle, which DESTROY opened (the game alone leaves it standing till a reload)
    [Fact]
    public void A_break_whose_id_two_live_objects_share_is_left() {
        Assert.Null(ArrivedBreaks.Of("Shellwood Twig Wall (1)", "Control", true, false, ["NAIL HIT", "DESTROY", "ACTIVATED"], 2));
        Assert.False(ArrivedBreaks.Waits(true, false, 2));
    }
}
