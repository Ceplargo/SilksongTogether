using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class BossCatalogTests {
    private const string SampleJson = """
        [{"flag": "defeatedMossMother", "scene": "Mosstown_03", "gate": "left1", "boss": "Moss Mother",
          "start": {"kind": "fsm", "object": "Moss Mother", "fsm": "Control", "state": "Idle", "event": "WAKE"},
          "area": {"kind": "trigger", "object": "Wake Trigger"},
          "needs": {"hasNeedolin": true}, "hp": 1000,
          "phases": [{"object": "Moss Mother", "fsm": "Control", "var": "Rage HP", "value": 500}]}]
        """;

    [Fact]
    public void A_start_matches_each_listed_state_and_event_and_no_part_of_one() {
        var start = new BossStart("fsm", "Boss Scene", "Control", "Idle|Wait", "ENTER|EARLY ENTER");
        Assert.True(start.StartsOn("Idle", "ENTER"));
        Assert.True(start.StartsOn("Wait", "EARLY ENTER"));
        Assert.False(start.StartsOn("Idle", "EARLY"));
        Assert.False(start.StartsOn("Id", "ENTER"));
        Assert.False(start.StartsOn("Run", "ENTER"));
        Assert.False(new BossStart("battleScene", "Battle Scene", null, null, null).StartsOn("Idle", "ENTER"));
    }

    [Fact]
    public void A_start_match_allocates_nothing() {
        // StartGate.ArmOnStart asks it for every FSM event until a gate is armed in a boss room
        var start = new BossStart("fsm", "Boss Scene", "Control", "Idle|Wait", "ENTER|EARLY ENTER");
        start.StartsOn("Wait", "EARLY ENTER");
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++) start.StartsOn("Wait", "EARLY ENTER");
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // (0.5 enemies B) a refight: the Ant Trapper's Init sends a fight after her encounter to Idle, which waits for her
    // Start Range's ENTER; the catalog's start is her first fight's bench break only (NOTES 744)
    private const string RefightJson = """
        [{"flag": "defeatedAntTrapper", "scene": "Bone_East_18b", "gate": "top1", "boss": "Bone Hunter Trapper",
          "start": {"kind": "fsm", "object": "Boss Scene", "fsm": "Control", "state": "Wait For Bench Break",
                    "event": "BENCH BREAK"},
          "refights": [{"state": "Idle", "event": "ENTER", "set": {"encounteredAntTrapper": true}, "range": "Start Range"}],
          "area": {"kind": "room"}, "hp": 900}]
        """;

    [Fact]
    public void Catalog_loads_a_refight_on_its_start_FSM() {
        var refight = BossCatalog.Load(RefightJson)[0].Refights!.Single();
        Assert.Equal(("fsm", "Boss Scene", "Control", "Idle", "ENTER"),
            (refight.Kind, refight.Object, refight.Fsm, refight.State, refight.Event));
    }

    [Fact]
    public void A_refight_is_held_only_with_refights_on_and_only_its_own_event_in_its_own_state() {
        var e = BossCatalog.Load(RefightJson)[0];
        Assert.True(e.Holds("Wait For Bench Break", "BENCH BREAK", false));
        Assert.True(e.Holds("Idle", "ENTER", true));
        Assert.False(e.Holds("Idle", "ENTER", false));  // the twin: StartGate.HoldsRefights skipped
        Assert.False(e.Holds("Idle", "BENCH BREAK", true));
        Assert.False(e.Holds("Wait For Bench Break", "ENTER", true));
    }

    [Fact]
    public void A_following_game_sends_the_event_its_state_waits_for() {
        var e = BossCatalog.Load(RefightJson)[0];
        Assert.Equal("BENCH BREAK", e.WaitingIn("Wait For Bench Break", true)?.FirstEvent);
        Assert.Equal("ENTER", e.WaitingIn("Idle", true)?.FirstEvent);
        Assert.Null(e.WaitingIn("Idle", false));
        Assert.Null(e.WaitingIn("Start Battle", true));
    }

    [Fact]
    public void Catalog_loads_start_and_area() {
        var e = BossCatalog.Load(SampleJson)[0];
        Assert.Equal(("fsm", "Control", "Idle", "WAKE"), (e.Start.Kind, e.Start.Fsm, e.Start.State, e.Start.Event));
        Assert.Equal("trigger", e.Area.Kind);
        Assert.Equal((1000, 500f), (e.Hp, e.Phases[0].Value));
    }

    [Fact]
    public void Catalog_loads_what_the_boss_needs_and_where_it_is() {
        var e = BossCatalog.Load(SampleJson)[0];
        Assert.Equal(("defeatedMossMother", "Mosstown_03", "Moss Mother"), (e.Flag, e.Scene, e.Boss));
        Assert.True(e.Needs["hasNeedolin"]);
        Assert.Equal("Wake Trigger", e.Area.Object);
    }

    // The Last Judge's refight: her room's own FSM switches Gate L on at her start, the way onward from right1, so the
    // catalog names it for a held fight to shut (round three's walk-past sweep)
    [Fact]
    public void Catalog_loads_what_a_held_fight_shuts_and_from_which_doors() {
        var onward = BossCatalog.Load(SampleJson.Replace("\"hp\":",
            "\"onward\": [{\"object\": \"Boss Scene/Gate L\", \"from\": [\"right1\"]}], \"hp\":"))[0].Onward!;
        Assert.Equal("Boss Scene/Gate L", onward[0].Object);
        Assert.Equal(new[] { "right1" }, onward[0].From);
        Assert.Empty(BossCatalog.Load(SampleJson)[0].Onward!);
    }

    [Fact]
    public void A_phase_can_be_a_fixed_number_in_an_action() {
        var e = BossCatalog.Load("""
            [{"flag": "f", "scene": "S", "gate": "g", "boss": "SG_head", "start": {"kind": "battleScene", "object": "B"},
              "area": {"kind": "room"}, "needs": {}, "hp": 500,
              "phases": [{"object": "SG_head", "fsm": "Phase Control", "state": "HP Check 1", "action": "CompareHP",
                          "field": "integer2", "value": 451}]}]
            """)[0];
        var phase = e.Phases[0];
        Assert.Equal((null, "HP Check 1", "CompareHP", "integer2", 451f),
            (phase.Var, phase.State, phase.Action, phase.Field, phase.Value));
    }

    [Fact]
    public void Room_area_and_battle_scene_start_need_no_fsm() {
        var e = BossCatalog.Load("""
            [{"flag": "f", "scene": "S", "gate": "g", "boss": "B", "start": {"kind": "battleScene", "object": "Battle Scene"},
              "area": {"kind": "room"}, "needs": {}, "hp": 5, "phases": []}]
            """)[0];
        Assert.Equal(("battleScene", "Battle Scene", null), (e.Start.Kind, e.Start.Object, e.Start.Fsm));
        Assert.Equal(("room", null), (e.Area.Kind, e.Area.Object));
        Assert.Empty(e.Phases);
    }

    // (0.7.2) the Bell Beast's room: her gates at x 68.2 and 103, the door left1 at x 2.3 (a test PC's measurement)
    private static BossArea BoxArea() => BossCatalog.Load("""
        [{"flag": "f", "scene": "S", "gate": "g", "boss": "B", "start": {"kind": "battleScene", "object": "Battle Scene"},
          "area": {"kind": "box", "box": [69.7, 0, 101.5, 30], "at": [87, 3.6]}, "needs": {}, "hp": 5, "phases": []}]
        """)[0].Area;

    [Theory]
    [InlineData(87f, 3.6f, true)]
    [InlineData(2.3f, 3.6f, false)]   // at the door
    [InlineData(67f, 3.6f, false)]    // against the left gate from outside
    [InlineData(104.2f, 3.6f, false)] // against the right one
    [InlineData(87f, 31f, false)]
    [InlineData(87f, -1f, false)]
    public void A_box_area_holds_who_is_past_the_gates(float x, float y, bool inside) =>
        Assert.Equal(inside, BoxArea().BoxHolds(x, y));

    // a friend who falls in the lava just past Lace's gate (x 78.4 to 82) goes back to the room's door: not inside yet
    // (probe_lace_pit). Past it the game has a safe place inside to put them back to
    [Theory]
    [InlineData(80f, 7.3f, false)]
    [InlineData(83.5f, 7.6f, true)]
    public void Laces_arena_begins_past_the_lava_behind_her_gate(float x, float y, bool inside) =>
        Assert.Equal(inside, BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")))
            .Single(e => e.Flag == "defeatedLace1").Area.BoxHolds(x, y));

    // (0.7.3) Bay_Cave_10: its door right1 at x 117, up a long way (hf-1.jsonl); the Blue Angel's start puts each hero at
    // x 50.3 or less, her arena
    [Theory]
    [InlineData(117.2f, 103.6f, false)]
    [InlineData(102.6f, 17.6f, false)]
    [InlineData(50.3f, 17f, true)]
    [InlineData(23.6f, 13.5f, true)]
    public void The_Blue_Angel_waits_for_a_friend_still_at_her_rooms_door(float x, float y, bool inside) {
        var angel = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")))
            .Single(e => e.Flag == "defeatedBlueAngel");
        Assert.Equal(inside, angel.Area.BoxHolds(x, y));
        Assert.True(angel.Holds("Unencountered", "HOOKED BOSS", refights: true));
        Assert.True(angel.Holds("Encountered", "ENTER", refights: true));
    }

    // (0.7.3) Bay_Island_Basement: her arena's Control, by its dump. She has no saved bool: her win is that arena's end
    [Fact]
    public void The_Blue_Whale_is_won_when_her_arena_ends_and_waits_for_both_at_her_range() {
        var whale = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")))
            .Single(e => e.Flag == "coopBlueWhale");
        Assert.Equal(new BossBeaten(null, null, null, "Boss Scene|Control|End"), whale.Beaten);
        Assert.True(whale.Holds("Idle", "ENTER", refights: true));
        Assert.Equal(new BossEnd("Boss Scene", "Control", "End", ["Idle", "Setup", "Battle Start"]).State, whale.End!.State);
        Assert.Equal(("trigger", "Start Range"), (whale.Area.Kind, whale.Area.Object));
        Assert.Equal(950, whale.Hp);
    }

    // (0.7.3) the Huge Gull, asleep on her nest (108.5, 169.7), wakes by a player near or by a hit; the boat lands at the sea
    [Theory]
    [InlineData(101f, 173f, true)]
    [InlineData(117f, 173f, true)]
    [InlineData(101f, 5.8f, false)]
    public void The_Huge_Gull_waits_for_a_friend_still_below_her_nest(float x, float y, bool inside) {
        var gull = Row("defeatedBayGull");
        Assert.Equal(inside, gull.Area.BoxHolds(x, y));
        Assert.True(gull.Holds("Rest", "WAKE", refights: true));
        Assert.True(gull.Holds("Rest", "TOOK DAMAGE", refights: true));
    }

    [Fact]
    public void The_taverns_gull_is_beaten_when_she_is_chased_off() {
        var gull = Row("bayHugeGullChasedFromTavern");
        Assert.True(gull.Holds("Ruckus", "WAKE", refights: true));
        // her stun, at 700 of her 1000, is what ends it
        var stun = Assert.Single(gull.Phases, p => p.Fsm != "Control");
        Assert.Equal(("Stun If HP Depleted", "Check", "CompareHP", "integer2", 700f),
            (stun.Fsm, stun.State, stun.Action, stun.Field, stun.Value));
    }

    // (0.7.4) each later phase starts the dancers at a health of its own, which no player count changed
    [Theory]
    [InlineData("defeatedCloverDancers", new[] { "Phase 2 HP" }, new[] { 580f })]
    [InlineData("defeatedCogworkDancers", new[] { "Phase 2 HP", "Phase 3 HP", "Phase 4 HP" }, new[] { 220f, 220f, 180f })]
    public void Both_pairs_of_dancers_scale_the_health_of_each_later_phase(string flag, string[] vars, float[] values) {
        var phases = Row(flag).Phases;
        Assert.All(phases, p => Assert.Equal(("Dancer Control", "Control"), (p.Object, p.Fsm)));
        Assert.Equal(vars, phases.Select(p => p.Var));
        Assert.Equal(values, phases.Select(p => p.Value));
    }

    // (0.7.4) as one Foreman dies, the other at 350 or less is healed by 200, to 350 at most: at base in a two-player fight,
    // the test caught a smaller share of its health and healed a smaller one (probe_health_points)
    [Theory]
    [InlineData("Upgrade Slasher")]
    [InlineData("Upgrade Thrower")]
    public void The_last_foremans_heal_scales_whole(string state) =>
        Assert.Equal(new (string?, string?, float)[] {
            ("CompareHP", "integer2", 350f), ("CallMethodProper", "parameters[0]", 200f), ("CallMethodProper", "parameters[1]", 350f)
        }, Row("defeatedDockForemen").Phases.Where(p => p.State == state && p.Object == "Boss Scene" && p.Fsm == "Control")
            .Select(p => (p.Action, p.Field, p.Value)));

    // (0.7.4) her Attack Choice compares its own two; at base, two players never saw her second phase: her third, at half
    // her health, came first
    [Fact]
    public void Lost_Laces_second_and_last_phase_scale() =>
        Assert.Equal(new[] { ("P2 HP", 1350f), ("P4 HP", 540f) },
            Row("coopLostLace").Phases.Where(p => p.Fsm == "Control").Select(p => (p.Var!, p.Value)));

    [Theory]
    [InlineData("integer2", "integer2", null)]
    [InlineData("parameters[0]", "parameters", 0)]
    [InlineData("parameters[1]", "parameters", 1)]
    [InlineData(null, "", null)]
    public void A_phases_field_can_be_one_of_a_calls_parameters(string? field, string name, int? at) =>
        Assert.Equal((name, at), new BossPhase("O", "F", null, 1f, Field: field).Slot());

    // (0.7.3) the Pirate Captain at the town, the last of the assault's waves: beaten as he kneels, before the talk that
    // saves it, so a player down then comes back for that talk
    [Fact]
    public void The_captain_at_the_town_is_beaten_as_he_kneels_or_once_saved() {
        var town = Row("defeatedBayTownAssault");
        Assert.Equal(("Bay_01", "battleScene", "Battle Scene", 400), (town.Scene, town.Start.Kind, town.Start.Object, town.Hp));
        Assert.Empty(town.Phases);  // his switch points are his last fight's alone
        Assert.Equal(new BossBeaten(null, null, null, "Bay Pirate Boss|Control|Activate NPC"), town.Beaten);
        Assert.True(BossCatalog.Won(town, _ => false, b => b == town.Beaten));
        Assert.True(BossCatalog.Won(town, TrueOnly("defeatedBayTownAssault"), _ => false));  // on a later visit: the save
        Assert.False(BossCatalog.Won(town, _ => false, _ => false));
    }

    // (0.7.3) of all listed rooms the town's alone; every other fight's battles end with the win, as before
    [Fact]
    public void Only_the_towns_battle_ends_with_its_captains_farewell() {
        var bosses = Shipped();
        Assert.Equal(new[] { ("Bay_01", "defeatedBayTownAssault") }, bosses.Select(b => b.Scene).Distinct()
            .Select(s => (Scene: s, Flag: BossCatalog.EndsWhenSaved(bosses, s))).Where(x => x.Flag != null).Select(x => (x.Scene, x.Flag!)));
        Assert.Null(BossCatalog.EndsWhenSaved(bosses, "Tut_01"));
    }

    // (0.7.3) Bay_Treasure_Island: the arena's ground is y 55, x 275.5 to 307.5 (his Control's Arena Min X, Max X); the
    // sea a friend still climbs through rises to 48.6
    [Theory]
    [InlineData(289.2f, 56.6f, true)]
    [InlineData(276f, 56.6f, true)]
    [InlineData(289f, 48f, false)]
    [InlineData(293f, 30f, false)]
    public void The_captains_last_fight_waits_for_a_friend_still_climbing(float x, float y, bool inside) {
        var last = Row("upgradedSeafarerCrest");
        Assert.Equal(inside, last.Area.BoxHolds(x, y));
        Assert.True(last.Holds("Idle", "CATCH", refights: true));
        Assert.Equal(new BossBeaten(null, null, null, "Bay Pirate Boss|Control|Activate Final NPC"), last.Beaten);
        Assert.Equal((1600, "P2 HP", 1280f, "P3 HP", 800f),
            (last.Hp, last.Phases[0].Var, last.Phases[0].Value, last.Phases[1].Var, last.Phases[1].Value));
    }

    // (0.7.3) Bay_Cave_11: the door left1 at (22, 9.6); the hulk lies at (177.8, 54.7)
    [Theory]
    [InlineData(22f, 9.6f, false)]
    [InlineData(178f, 53f, true)]
    [InlineData(153f, 53f, true)]
    public void The_kelp_crew_waits_for_a_friend_still_at_the_caves_door(float x, float y, bool inside) {
        var crew = Row("defeatedKelpPirateCrew");
        Assert.Equal(inside, crew.Area.BoxHolds(x, y));
        Assert.True(crew.Holds("Unencountered", "INTERACT", refights: true));
        Assert.True(crew.Holds("Encountered", "REFIGHT", refights: true));
    }

    private static IReadOnlyList<BossEntry> Shipped() =>
        BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));

    private static BossEntry Row(string flag) => Shipped().Single(e => e.Flag == flag);

    [Fact]
    public void A_box_rooms_gates_wait_for_the_hero_outside_and_only_their_close_does() {
        Assert.True(BoxArea().GateWaits("BG CLOSE", 2.3f, 3.6f));
        Assert.True(BoxArea().GateWaits("BG QUICK CLOSE", 2.3f, 3.6f));
        Assert.False(BoxArea().GateWaits("BG CLOSE", 87f, 3.6f));
        Assert.False(BoxArea().GateWaits("BG OPEN", 2.3f, 3.6f));
        Assert.False(new BossArea("room", null).GateWaits("BG CLOSE", 2.3f, 3.6f));
        Assert.False(new BossArea("trigger", "Start Range").GateWaits("BG CLOSE", 2.3f, 3.6f));
    }

    [Fact]
    public void A_follow_names_the_states_whose_sends_the_others_repeat() {
        var e = BossCatalog.Load(FollowJson(", \"echo\": \"NPCs Start Singing|Needolin End\""))[0];
        Assert.Equal(["NPCs Start Singing", "Needolin End"], e.Follow!.Echo);
    }

    [Fact]
    public void A_follow_without_echo_repeats_nothing() => Assert.Empty(BossCatalog.Load(FollowJson(""))[0].Follow!.Echo);

    [Fact]
    public void An_echo_with_a_next_state_is_sent_only_on_that_move() {
        var follow = new BossFollow("Intro Flare", "In Range", ["NPCs Start Singing>NPCs Singing Wait", "Needolin End"]);
        Assert.Equal("NPCs Start Singing", follow.EchoOn("NPCs Start Singing", "NPCs Singing Wait"));
        // her bells not all rung: the state cancels to Wait For Cancel, and the host's pilgrims stay silent
        Assert.Null(follow.EchoOn("NPCs Start Singing", "Wait For Cancel"));
        Assert.Null(follow.EchoOn("In Range", "NPCs Start Singing"));
        Assert.Equal("Needolin End", follow.EchoOn("Start Gate", "Needolin End"));
        Assert.True(follow.Echoes("NPCs Start Singing"));
        Assert.False(follow.Echoes("NPCs Singing Wait"));
    }

    private static string FollowJson(string echo) =>
        "[{\"flag\": \"f\", \"scene\": \"S\", \"gate\": \"g\", \"boss\": \"B\", " +
        "\"start\": {\"kind\": \"fsm\", \"object\": \"Boss Scene\", \"fsm\": \"Control\", \"state\": \"Out\", \"event\": \"ENTER\"}, " +
        "\"area\": {\"kind\": \"room\"}, \"needs\": {}, \"hp\": 5, \"phases\": [], " +
        $"\"follow\": {{\"state\": \"Intro Flare\", \"from\": \"In Range\"{echo}}}}}]";

    [Fact]
    public void Entry_without_a_start_is_refused() =>
        Assert.Throws<FormatException>(() => BossCatalog.Load("""[{"flag": "f", "scene": "S", "hp": 5}]"""));

    private static BossEntry Room(string flag, string scene, params (string Name, bool Value)[] needs) =>
        new(flag, scene, "left1", "Boss", new BossStart("fsm", "Boss", "Control", "Idle", "GO"), new BossArea("room", null),
            needs.ToDictionary(n => n.Name, n => n.Value), 100, new List<BossPhase>());

    // The three rooms that hold two catalog entries, in the catalog's order
    private static readonly BossEntry[] SharedRooms = {
        Room("defeatedBoneFlyerGiantGolemScene", "Bone_East_08"),
        Room("defeatedSongGolem", "Bone_East_08", ("hasBrolly", true)),
        Room("defeatedTormentedTrobbio", "Library_13", ("blackThreadWorld", true)),
        Room("defeatedTrobbio", "Library_13"),
        Room("skullKingDefeated", "Bone_15"),
        Room("skullKingDefeatedBlackThreaded", "Bone_15", ("blackThreadWorld", true))
    };

    // 0.5.1 enemies B (the project's ruling, NOTES 765): the Summoned Saviour's and the Moss Mother pair's wins
    // set no PlayerData bool, so their rows are keyed by a name no PlayerData field has (tools/tests/test_boss_catalog.py
    // checks it); GetBool reads it false, so each stays its room's candidate, and the room's own state ends the fight
    [Theory]
    [InlineData("Bone_Steel_Servant", "coopSummonedSaviour")]
    [InlineData("Weave_03", "coopWeaveMossMothers")]
    [InlineData("Tut_02", "coopMossEvolver")]
    [InlineData("Abyss_Cocoon", "coopLostLace")]  // no "beaten" test: her candidate on every visit, as in the game
    [InlineData("Bay_Island_Basement", "coopBlueWhale")]  // (0.7.3) her death saves nothing: she is there until the submersible leaves
    [InlineData("Crawl_10", "coopZango")]  // (0.6, NOTES 1088) Plasmified Zango: his death saves nothing, as hers
    public void A_win_with_no_flag_is_its_rooms_candidate_by_its_own_key(string scene, string key) {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        // blackThreadWorld true: the Moss Evolver's row needs it (the other rows need nothing)
        Assert.Equal(new[] { key }, BossCatalog.Candidates(shipped, scene, TrueOnly("blackThreadWorld")).Select(e => e.Flag).ToArray());
    }

    private static Func<string, bool> TrueOnly(params string[] names) => name => names.Contains(name);

    // (0.5.1, the project's ruling (a)) what a real win saves, in the game alone (probe_win_keys,
    // 2026-12-01_140103-alone-probe_win_keys-pair2): the Saviour's quest at his talk after it, the Mothers' BattleScene's
    // saved bool
    [Fact]
    public void Catalog_loads_how_a_win_with_no_flag_is_beaten() {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        Assert.Equal(new BossBeaten("Steel Sentinel Pt2", null, "Steel Servant Scene/Battle Scene"),
            shipped.Single(b => b.Flag == "coopSummonedSaviour").Beaten);
        Assert.Equal(new BossBeaten(null, "Weave_03/Boss Scene", null), shipped.Single(b => b.Flag == "coopWeaveMossMothers").Beaten);
        // (0.6 enemies B, Task 2 Step 2) the Moss Evolver's real kill saves her own saved bool and no PlayerData bool
        // (probe_act3_wins, local/6B-act3-wins-7b.log: hasKilled alone, then Tut_02/Mossbone Mother Ambient on leaving)
        Assert.Equal(new BossBeaten(null, "Tut_02/Mossbone Mother Ambient", null),
            shipped.Single(b => b.Flag == "coopMossEvolver").Beaten);
        Assert.Equal(["coopSummonedSaviour", "coopWeaveMossMothers", "coopMossEvolver", "coopBlueWhale", "defeatedBayTownAssault", "upgradedSeafarerCrest"],
            shipped.Where(b => b.Beaten != null).Select(b => b.Flag));
    }

    [Theory]
    [InlineData("Bone_Steel_Servant", "coopSummonedSaviour")]
    [InlineData("Weave_03", "coopWeaveMossMothers")]
    [InlineData("Tut_02", "coopMossEvolver")]
    public void A_win_with_no_flag_is_no_candidate_once_beaten(string scene, string key) {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var row = shipped.Single(b => b.Flag == key);
        Assert.True(BossCatalog.Won(row, _ => false, b => b == row.Beaten));
        Assert.Empty(BossCatalog.Candidates(shipped, scene, TrueOnly("blackThreadWorld"), b => b == row.Beaten));
        Assert.False(BossCatalog.Won(row, _ => true, _ => false));  // its key read as a flag says nothing
    }

    [Theory]
    [InlineData("defeatedCrowCourt", "defeatedCrowCourt", true, true)] // the court's arena ended: won now, not 13.5 s on
    [InlineData("defeatedCrowCourt", "defeatedCrowCourt", false, false)] // still fighting
    [InlineData("defeatedCrowCourt", "", true, false)] // an arena that saves nothing says nothing of the boss
    [InlineData("defeatedCrowCourt", "defeatedBroodMother", true, false)] // another boss's arena
    public void A_fight_whose_arena_saves_its_flag_is_won_as_that_arena_ends(string flag, string saves, bool completed,
        bool won) => Assert.Equal(won, BossCatalog.WonByArena(flag, saves, completed));

    [Theory]
    [InlineData(true, 0f, true)] // the Shaman's flag saved as she dies, her arena not over: wait
    [InlineData(true, 14.9f, true)]
    [InlineData(true, 15f, false)] // an arena that never ends holds no fight
    [InlineData(false, 0f, false)] // no arena saves it, or it ended: won now
    public void A_saved_flag_waits_for_the_arena_that_saves_it_too(bool arenaOpen, float since, bool waits) =>
        Assert.Equal(waits, BossCatalog.WinWaitsForArena(arenaOpen, since));

    [Fact]
    public void A_row_with_a_flag_is_won_and_a_candidate_by_its_flag_alone() {
        // the flag path unchanged: a "beaten" read that would say won is never asked for a row without the field
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var ward = shipped.Single(b => b.Flag == "wardBossDefeated");
        Assert.Null(ward.Beaten);
        Assert.False(BossCatalog.Won(ward, _ => false, _ => true));
        Assert.True(BossCatalog.Won(ward, TrueOnly("wardBossDefeated"), _ => false));
        Assert.Equal(["wardBossDefeated"],
            BossCatalog.Candidates(shipped, "Ward_02", TrueOnly("collectedWardBossKey"), _ => true).Select(e => e.Flag));
        Assert.Empty(BossCatalog.Candidates(shipped, "Ward_02", TrueOnly("collectedWardBossKey", "wardBossDefeated"), _ => false));
    }

    private static string[] Candidates(string scene, Func<string, bool> playerData) =>
        BossCatalog.Candidates(SharedRooms, scene, playerData).Select(e => e.Flag).ToArray();

    [Fact]
    public void Before_the_black_thread_the_Trobbio_room_holds_Trobbio() =>
        Assert.Equal(new[] { "defeatedTrobbio" }, Candidates("Library_13", TrueOnly()));

    [Fact]
    public void A_variant_whose_needs_hold_comes_before_the_plain_fight() {
        Assert.Equal(new[] { "defeatedTormentedTrobbio", "defeatedTrobbio" }, Candidates("Library_13", TrueOnly("blackThreadWorld")));
        Assert.Equal(new[] { "skullKingDefeatedBlackThreaded", "skullKingDefeated" }, Candidates("Bone_15", TrueOnly("blackThreadWorld")));
    }

    [Fact]
    public void The_Song_Golem_comes_first_and_the_rematch_is_still_a_candidate() =>
        Assert.Equal(new[] { "defeatedSongGolem", "defeatedBoneFlyerGiantGolemScene" }, Candidates("Bone_East_08", TrueOnly("hasBrolly")));

    [Fact]
    public void A_beaten_boss_is_no_candidate() =>
        Assert.Equal(new[] { "skullKingDefeated" },
            Candidates("Bone_15", TrueOnly("blackThreadWorld", "skullKingDefeatedBlackThreaded")));

    // The Dock Foremen: two bodies, and the room gives each its own health (the game's own value can differ: the Clover
    // Dancers' room sets 580 where the game's starting value is 300)
    [Fact]
    public void Each_body_scales_from_the_health_its_room_gives_it() {
        var e = BossCatalog.Load("""
            [{"flag": "defeatedDockForemen", "scene": "Dock_09", "gate": "left1", "boss": "Dock Guard Slasher|Dock Guard Thrower",
              "start": {"kind": "fsm", "object": "Boss Scene", "fsm": "Control", "state": "Battle Ready", "event": "ENTER"},
              "area": {"kind": "room"}, "needs": {}, "hp": 720, "bodyHp": {"Dock Guard Thrower": 520}, "phases": []}]
            """)[0];
        Assert.Equal((720, 520), (e.BaseHp("Dock Guard Slasher"), e.BaseHp("Dock Guard Thrower")));
    }

    // The Last Judge's first fight: her intro (the Needolin, the bell locks, her leap) runs in the scene host's game
    // only, so the other games' arenas, still In Range, follow it to Intro Flare
    [Fact]
    public void An_arena_with_a_long_intro_names_where_the_others_follow_it() {
        var e = BossCatalog.Load("""
            [{"flag": "defeatedLastJudge", "scene": "Coral_Judge_Arena", "gate": "right1", "boss": "Last Judge",
              "start": {"kind": "fsm", "object": "Boss Scene", "fsm": "Control", "state": "Out of Range|Encountered", "event": "ENTER"},
              "area": {"kind": "trigger", "object": "Needolin Range|Refight Range"}, "needs": {}, "hp": 720, "phases": [],
              "follow": {"state": "Intro Flare", "from": "In Range"}}]
            """)[0];
        Assert.NotNull(e.Follow);
        Assert.Equal(("Intro Flare", "In Range"), (e.Follow!.State, e.Follow.From));
        Assert.Null(BossCatalog.Load(SampleJson)[0].Follow);
    }

    // The Widow's room ends on its Boss Scene's own state, which only the game whose player rang her shrine reaches: a
    // game still waiting before it goes there too
    [Fact]
    public void A_room_that_ends_on_its_own_state_names_it_and_the_states_before_it() {
        var e = BossCatalog.Load("""
            [{"flag": "spinnerDefeated", "scene": "Belltown_Shrine", "gate": "right1", "boss": "Spinner Boss",
              "start": {"kind": "fsm", "object": "Spinner Boss", "fsm": "Control", "state": "Dormant", "event": "BATTLE START"},
              "area": {"kind": "room"}, "needs": {}, "hp": 360, "phases": [],
              "end": {"object": "Boss Scene", "fsm": "Control", "state": "Set Sequence Completed", "from": "Speak Ready|Defeated"}}]
            """)[0];
        Assert.Equal(("Boss Scene", "Control", "Set Sequence Completed"), (e.End!.Object, e.End.Fsm, e.End.State));
        Assert.Equal(["Speak Ready", "Defeated"], e.End.From);
        Assert.Null(BossCatalog.Load(SampleJson)[0].End);
    }

    // The Widow's talk takes the talker's hero and only her own roar gives it back, which runs in the scene host's game
    // only: a game that does not run her gives its hero back once her fight starts there
    [Fact]
    public void A_boss_whose_start_leaves_the_hero_held_says_so_as_the_widow_and_karmelita_do() {
        var e = BossCatalog.Load("""
            [{"flag": "spinnerDefeated", "scene": "Belltown_Shrine", "gate": "right1", "boss": "Spinner Boss",
              "start": {"kind": "fsm", "object": "Spinner Boss", "fsm": "Control", "state": "Dormant", "event": "BATTLE START"},
              "area": {"kind": "room"}, "needs": {}, "hp": 360, "phases": [], "release": true}]
            """)[0];
        Assert.True(e.Release);
        Assert.False(BossCatalog.Load(SampleJson)[0].Release);
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        Assert.Equal(["defeatedAntQueen", "spinnerDefeated"], shipped.Where(b => b.Release).Select(b => b.Flag));
    }

    [Fact]
    public void A_boss_room_whose_wave_arenas_are_not_its_fight_lets_them_follow_as_ordinary_arenas() {
        // (0.6 world B, 6a) Memory_Coral_Tower: four chamber arenas before the Coral King, none of them his fight; as a
        // catalog room they started and ended in one game only, and "friend alone" shut the friend in (NOTES 1023)
        var e = BossCatalog.Load("""
            [{"flag": "defeatedCoralKing", "scene": "Memory_Coral_Tower", "gate": "door_wakeInMemory", "boss": "Coral King",
              "start": {"kind": "fsm", "object": "Coral King", "fsm": "Control", "state": "Dormant", "event": "BATTLE START"},
              "area": {"kind": "room"}, "needs": {}, "hp": 1650, "phases": [], "ordinaryArenas": true}]
            """);
        Assert.True(e[0].OrdinaryArenas);
        Assert.False(BossCatalog.Load(SampleJson)[0].OrdinaryArenas);
        Assert.False(BossCatalog.ArenaRoom(e, "Memory_Coral_Tower", ordinaryArenas: true));
        Assert.True(BossCatalog.ArenaRoom(e, "Memory_Coral_Tower", ordinaryArenas: false));  // the twin's switch off
        Assert.False(BossCatalog.ArenaRoom(e, "Tut_01", ordinaryArenas: true));
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        Assert.Equal(["defeatedCoralKing"], shipped.Where(b => b.OrdinaryArenas).Select(b => b.Flag));
        Assert.True(BossCatalog.ArenaRoom(shipped, "Tut_03", ordinaryArenas: true));  // Moss Mother's arena is her fight
    }

    [Fact]
    public void The_Ant_Trappers_arena_follows_the_scene_hosts_into_Enter_Pause() {
        // (coop) on a first meeting the other games' arenas waited in Idle for their own hero under the lid it removes,
        // so their Unencountered Floor stayed (bosses Task 19, NOTES 327)
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var follow = shipped.Single(b => b.Flag == "defeatedAntTrapper").Follow;
        Assert.NotNull(follow);
        Assert.Equal("Enter Pause", follow!.State);
        Assert.Equal(["Idle", "Idle 2", "Wait For Bench Break"], follow.From.Split('|'));
    }

    [Fact]
    public void The_Ant_Trappers_rematch_is_held_where_the_1_1_game_waits_for_it() {
        // (0.7 test PC) the game's 1.1 build sends an encountered fight to Idle 2 and its Reencounter Start Range; the
        // catalog held Idle alone, so a rematch began unheld and unscaled (test PC, 2026-12-17_002410)
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var e = shipped.Single(b => b.Flag == "defeatedAntTrapper");
        Assert.True(e.Holds("Idle 2", "ENTER", true));
        Assert.False(e.Holds("Idle 2", "ENTER", false));  // the twin: StartGate.HoldsRefights skipped
        Assert.Equal("ENTER", e.WaitingIn("Idle 2", true)?.FirstEvent);
    }

    [Fact]
    public void The_Ant_Trappers_held_bench_break_is_followed_by_the_ENTER_her_room_missed() {
        // (0.7.2) her trap bench drops its player through her Start Range, whose ENTER her room hears in Idle only. With
        // the bench's BENCH BREAK held the room was not there yet: her fight never began for either player (trapper_bench)
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var start = shipped.Single(b => b.Flag == "defeatedAntTrapper").Start;
        Assert.Equal("ENTER", start.ThenAfter("BENCH BREAK"));
        Assert.Null(start.ThenAfter("ENTER"));  // a rematch's own held start goes once
        Assert.All(shipped.Where(b => b.Flag != "defeatedAntTrapper"), b => Assert.Null(b.Start.ThenAfter(b.Start.FirstEvent ?? "")));
    }

    [Fact]
    public void The_Phantoms_room_ends_for_a_player_whose_Boss_Scene_never_started() {
        // (coop) a friend who quits during her fight and joins again loads Organ_01 with its Boss Scene in Init (her
        // fight's start is long past) and Battle Gate (1) in Double Close from the load; the host's win reached End,
        // whose BG OPEN opened both gates, but the friend's never left Init, so Battle Gate (1) stayed shut there
        // (0.3.23 world Task 16, K4: phgates-p4)
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        var end = shipped.Single(b => b.Flag == "defeatedPhantom").End;
        Assert.NotNull(end);
        Assert.Equal(("Boss Scene", "Control", "End"), (end!.Object, end.Fsm, end.State));
        Assert.Equal(["Init"], end.From);
    }
}
