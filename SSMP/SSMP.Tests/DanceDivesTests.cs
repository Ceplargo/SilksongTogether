using System.Linq;
using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (0.7.1 hits, NOTES 2835) state and object names as Cog_Dancers' dump has them
public class DanceDivesTests {
    [Fact]
    public void Every_patterns_dives_are_held_where_they_are_set_off() {
        var held = StagePicks.Senders["Dancer A"];
        Assert.Equal([.. DanceDives.Patterns, ""], held.Select(p => p.Container)); // "": the arena, for its ring
        Assert.Equal(7, held.Length);
        Assert.All(held, p => Assert.True(p.PicksOnly));
        Assert.True(StagePicks.Holds("Attack", "ActivateGameObject"));
        Assert.False(StagePicks.Holds("Attack", "ArrayGetNext")); // the pattern runs out by itself, back to Idle
    }

    [Theory]
    [InlineData("Dancer A", "Cog_Dancers_boss", true)]
    [InlineData("Dancer A", "Clover_10", false)] // the same names, two of ten patterns alike
    [InlineData("Clover Dancer A", "Clover_10", true)]
    [InlineData("Trobbio", "Library_13", true)]
    public void Only_the_Cogwork_Dancers_dives_are_followed(string enemy, string scene, bool follows) =>
        Assert.Equal(follows, DanceDives.Follows(enemy, scene));

    [Theory]
    [InlineData("Dancer A", "Clover_10", "Clover Dancer A")]
    [InlineData("Dancer B", "Clover_10", "Clover Dancer B")]
    [InlineData("Dancer A", "Cog_Dancers_boss", "Dancer A")]
    [InlineData("Dancer B", "Cog_Dancers_boss", "Dancer B")]
    [InlineData("Clasher", "Clover_10", "Clasher")]
    public void A_Clover_dancers_stage_is_its_own(string enemy, string scene, string stage) =>
        Assert.Equal(stage, DanceDives.StageOf(enemy, scene));

    [Theory]
    [InlineData("Cog_Dancers_boss", true)]
    [InlineData("Clover_10", true)] // (0.7.1 sounds B, NOTES 1244) the same arena, its Combo Look the same five actions
    [InlineData("Library_13", false)]
    public void Both_rooms_arenas_show_the_rooms_combo_ring(string scene, bool rings) =>
        Assert.Equal(rings, DanceDives.RingsIn(scene));

    [Fact]
    public void The_Clover_arenas_ring_is_held_by_one_dancer() {
        Assert.Contains(("", "Control", true), StagePicks.Senders["Clover Dancer A"]); // "": the arena
        Assert.DoesNotContain(StagePicks.Senders["Clover Dancer B"], p => p.Container == "");
    }

    [Fact]
    public void The_Clover_dancers_hold_all_ten_patterns_between_them() {
        var held = DanceDives.Clover.SelectMany(c => StagePicks.Senders[c.Stage]).Select(p => p.Container)
            .Where(c => c != "").ToArray();
        Assert.Equal(10, held.Distinct().Count());
        Assert.Equal(10, held.Length);
    }

    [Theory]
    [InlineData("cog_dancer_fast_charge", true)]
    [InlineData("cog_dancer_fast_charge (11)", true)]
    [InlineData("clover_dancer_fast_charge (1)", true)]
    [InlineData("clover_dancer_blade_sphere(Clone)", false)]
    [InlineData("cog_dancer_blade_sphere(Clone)", false)]
    public void Only_a_dives_parts_are_its_own_animations(string name, bool own) =>
        Assert.Equal(own, DanceDives.OwnParts(name));

    [Theory]
    [InlineData("Combo Look", "ActivateGameObject", true)] // Join Glow, Join Ring
    [InlineData("Combo Look", "PlayAudioEvent", true)]
    [InlineData("Combo Look", "SendEventByName", false)]
    [InlineData("Deactivate Positions", "ActivateGameObject", false)]
    [InlineData("Final Kill", "ActivateGameObject", false)] // its pieces, at the dancer who died
    public void The_arena_holds_the_rings_show_alone(string state, string action, bool holds) =>
        Assert.Equal(holds, StagePicks.Holds(state, action, "Dancer Control"));

    // NOTES 2990: each began 0.000 s after the room's beat, every time, in two whole fights
    [Theory]
    [InlineData("Swing R Out", "Swing L In", 0.7f, 0.75f, false)] // the room has beaten, this game not yet: beat now
    [InlineData("Swing L In", "Swing L In", 0.02f, 0.75f, true)] // its own timer was first
    // a hit paused the room's game alone: its beat comes over half a beat after this game's own, and is still the same one
    [InlineData("Swing L In", "Swing L In", 0.43f, 0.75f, true)]
    [InlineData("Swing R Out", "Swing L In", 0.1f, 1.25f, false)] // whatever the time says
    [InlineData("Reset Pause", "Reset Pause", 0.7f, 0.75f, false)] // at rest the pendulum tells nothing: the time does
    [InlineData("Reset Pause", "Reset Pause", 0.05f, 0.75f, true)]
    [InlineData("Swing R In", "Reset Beat", 0.05f, 0.75f, true)]
    // a stopped game's clock stands still: its last swing before the rest is a beat behind (2026-12-20_074531-pair4)
    [InlineData("Swing L Out", "Reset Pause", 0.02f, 0.75f, false)]
    public void A_beat_this_game_already_had_is_not_beaten_again(string own, string room, float since, float beat, bool had) =>
        Assert.Equal(had, DanceDives.HadBeat(own, room, since, beat));

    [Theory]
    [InlineData("Swing R In", "Swing R In", 0)]
    [InlineData("Swing R In", "Swing R Out", 1)]
    [InlineData("Swing R Out", "Swing R In", 3)] // round by Swing L In, Swing L Out
    [InlineData("Swing L Out", "Swing R In", 1)]
    [InlineData("Reset Pause", "Swing R In", 0)] // waiting for its arena's word: a beat does nothing there
    [InlineData("Swing R In", "Reset Pause", 0)]
    [InlineData("Reset Beat", "Swing R In", 1)]
    [InlineData("Reset Beat", "Swing R Out", 2)]
    public void The_pendulum_is_brought_to_the_rooms_swing(string own, string room, int beats) =>
        Assert.Equal(beats, DanceDives.Behind(own, room));

    // the other game's arena said RESTART 0.04 s after the room's beat: no swing for that beat (2026-12-20_073513-pair4)
    [Theory]
    [InlineData("Reset Pause", "Swing R In", "RESTART")]
    [InlineData("Reset Pause", "Reset Beat", "RESTART")]
    [InlineData("Swing R In", "Reset Beat", "RESET")] // and RESTART after it
    [InlineData("Swing R In", "Reset Pause", "RESET")] // the room's rests and this one would swing on
    [InlineData("Reset Pause", "Reset Pause", null)]
    [InlineData("Reset Beat", "Swing R In", null)]
    [InlineData("Swing R In", "Swing R In", null)]
    [InlineData("Swing L In", "Reset Pause", null)] // it can rest from Swing R In alone
    [InlineData("Reset Pause", "", null)]
    public void The_pendulum_rests_as_the_rooms_does(string own, string room, string? word) =>
        Assert.Equal(word, DanceDives.Rest(own, room));

    [Theory]
    [InlineData("Stop", "Stop", false)] // the beat its dancers landed on: the room's arena waits too
    [InlineData("Stop", "P2 Music", true)]
    [InlineData("Dormant", "P1 Music", true)] // its wait began a moment before that beat, or after it
    [InlineData("P1 Music", "P2 Music", true)] // its dancers are still down: it starts as they land
    [InlineData("Dormant", "Dormant", false)]
    [InlineData("P2 Music", "P2 Music", false)]
    [InlineData("P1 Music", "Stop", false)]
    [InlineData("Stop", "", false)]
    public void A_phase_starts_once_the_rooms_has(string own, string room, bool starts) =>
        Assert.Equal(starts, DanceDives.Starts(own, room));

    [Theory]
    [InlineData("Wait", true)]
    [InlineData("Wait 3", true)]
    [InlineData("Wait For Dancer", false)]
    [InlineData("Windup 1", false)]
    public void The_arena_waits_for_a_phases_first_beat(string arena, bool waits) =>
        Assert.Equal(waits, DanceDives.Waits(arena));

    [Fact]
    public void A_patterns_dives_speak_with_different_voices_the_same_in_every_game() {
        const string dive = "cog_dancer_fast_charge";
        var voices = new System.Collections.Generic.HashSet<int>();
        for (var i = 0; i < 12; i++) {
            var voice = DanceDives.Voice(200, i == 0 ? dive : $"{dive} ({i})", "character", 13);
            Assert.InRange(voice, 0, 12);
            Assert.True(voices.Add(voice));
        }

        Assert.NotEqual(DanceDives.Voice(200, dive, "character", 13), DanceDives.Voice(201, dive, "character", 13));
        Assert.Equal(0, DanceDives.Voice(200, dive, "character", 1));
    }

    [Theory]
    [InlineData("Dancer A(Clone)", "Catch", true)]
    [InlineData("Dancer B", "Catch", true)]
    [InlineData("Dancer A", "Invis", false)]
    [InlineData("Trobbio", "Catch", false)]
    public void The_catchs_drop_is_copied(string enemy, string state, bool copied) =>
        Assert.Equal(copied, DanceDives.Drops(enemy, state));

    [Theory]
    [InlineData("Pattern 1")]
    [InlineData("Sequence 1A 3")]
    [InlineData("Combo Look")]
    [InlineData("Dive Return")] // its dive is over, TELE IN already sent to nobody
    [InlineData("Dive Phase")]
    [InlineData("")]
    public void A_dancer_left_off_screen_is_called_in_when_no_dive_here_will(string arena) {
        Assert.Equal(DanceDives.Back.CallIn, DanceDives.BackOf("Out", arena));
        Assert.Equal(DanceDives.Back.CallIn, DanceDives.BackOf("Out 2", arena)); // a Clover Dancer's
    }

    [Theory]
    [InlineData("Dive Tele Out")]
    [InlineData("Dive Tele Out 2")]
    [InlineData("Dive Pattern")]
    [InlineData("Dive Pattern 2")]
    [InlineData("Retry Frame 2")]
    [InlineData("Diving 1")]
    [InlineData("Diving 3")]
    [InlineData("Dive End Beat")]
    public void This_games_own_dive_calls_it_in(string arena) {
        Assert.Equal(DanceDives.Back.Wait, DanceDives.BackOf("Out", arena));
        Assert.Equal(DanceDives.Back.Wait, DanceDives.BackOf("Out 2", arena));
    }

    // the room's game cut off mid-dive: the other game's dives went off three times over (2026-12-20_124043-pair3)
    [Theory]
    [InlineData("cog_dancer_fast_charge (4)", true)]
    [InlineData("clover_dancer_fast_charge", true)]
    [InlineData("Death Chunks 1", false)]
    public void A_dive_that_ended_here_is_not_set_off_again(string name, bool once) =>
        Assert.Equal(once, DanceDives.DivesOnce(name));

    // the Clover Dancers' fight stood still after a takeover mid-dive (a test PC's 2026-12-20_105141)
    [Theory]
    [InlineData("Cog_Dancers_boss", true)]
    [InlineData("Clover_10", true)]
    [InlineData("Library_13", false)]
    public void Both_rooms_dancers_are_called_in(string scene, bool calls) =>
        Assert.Equal(calls, DanceDives.CallsIn(scene));

    [Theory]
    [InlineData("Tele Out")]
    [InlineData("Tele Out 2")]
    [InlineData("Tele Out Type")]
    public void One_still_leaving_is_looked_at_again(string dancer) =>
        Assert.Equal(DanceDives.Back.Wait, DanceDives.BackOf(dancer, "Pattern 1"));

    [Theory]
    [InlineData("Return", "Stomp", "PTN 1")] // it goes on only by what a dancer's own FSM told it, and copies run none
    [InlineData("Dive Return", "Idle", "PTN 1")]
    [InlineData("Wait For Dancer", "Idle", "DANCERS READY")]
    [InlineData("Wait For Dancer", "Land Alone", "DANCERS READY")]
    [InlineData("Wait For Dancer", "Aiming", "DANCERS READY")] // it waits for the arena's GO (fix5-leave-alone stood here)
    [InlineData("Wait For Dancer", "Combo Look", "DANCERS READY")]
    [InlineData("Wait For Dancer", "To Middle", null)]
    [InlineData("Wait For Dancer", "Death Stagger", null)]
    [InlineData("Wait For Dancer", "Float Down", null)] // it says so itself as it lands
    [InlineData("Sequence 2B 14", "Idle", null)]
    [InlineData("Dancers Stunned", "Idle", null)]
    public void An_arena_that_stands_still_at_a_takeover_goes_on(string arena, string dancer, string? told) =>
        Assert.Equal(told, DanceDives.GoesOn(arena, dancer));

    [Theory]
    [InlineData("Idle")]
    [InlineData("Tele In")]
    [InlineData("Catch Spin")]
    public void One_on_screen_is_left_alone(string dancer) =>
        Assert.Equal(DanceDives.Back.Done, DanceDives.BackOf(dancer, "Pattern 1"));

    // a combo under way at the takeover ended in Return 0.47 s later, and both dancers stood from then on
    // (dancer_dives, 2026-12-20_063249-pair3)
    [Theory]
    [InlineData("Combo Look", true)]
    [InlineData("Combo Return 2", true)]
    [InlineData("Wait For Dancer", true)]
    [InlineData("Return", false)]
    [InlineData("Sequence 1A 1", false)]
    [InlineData("Diving 1", false)]
    public void An_arena_in_a_combo_is_watched_to_its_end(string arena, bool watched) =>
        Assert.Equal(watched, DanceDives.MayStand(arena));

    [Theory]
    [InlineData(1f, 100f, 4f)] // far off: put there (100 is 4 into a turn of 6)
    [InlineData(4f, 100f, 4f)]
    [InlineData(3.9f, 100f, 3.902f)] // a little behind or ahead: a fifth of its speed
    [InlineData(4.1f, 100f, 4.098f)]
    [InlineData(5.95f, 102.05f, 5.952f)] // over the turn's end is near
    [InlineData(0.05f, 101.95f, 0.048f)]
    public void A_wheel_goes_to_the_rooms_clock(float elapsed, float clock, float at) =>
        Assert.Equal(at, DanceDives.TurnedTo(elapsed, 6f, clock, 0.01f), 3);

    [Fact]
    public void One_off_camera_is_put_there() =>
        Assert.Equal(4f, DanceDives.TurnedTo(3.7f, 6f, 100f, float.MaxValue), 3);
}
