using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class PersistentApplyTests {
    [Theory]
    [InlineData(true, false, false, true)]   // Bay_Fort_06's lever: its "hit" to its bool
    [InlineData(true, true, true, true)]     // and its side to its int
    [InlineData(true, true, false, false)]   // never the one to the other
    [InlineData(true, false, true, false)]
    [InlineData(false, false, false, false)] // another object's
    [InlineData(false, true, true, false)]
    public void An_arrived_value_goes_to_its_own_kind_of_its_own_id(bool sameId, bool watchedInt, bool arrivedInt, bool expected) =>
        Assert.Equal(expected, PersistentApply.Takes(sameId, watchedInt, arrivedInt));

    [Theory]
    [InlineData(true, true)]   // a lever, a wall, an enemy's death: the game saves it on leaving the room
    [InlineData(false, false)] // Hang_04's smash_floor tiles: their save condition is not met, so the game alone skips them
    public void A_change_the_game_itself_does_not_save_is_not_sent(bool gameSaves, bool expected) =>
        Assert.Equal(expected, PersistentApply.SendsChange(gameSaves));

    [Theory]
    [InlineData(true, true)]   // Library_09's Garmond scene writes Song Pilgrim 03 dead: on SSMP's sync list
    [InlineData(false, false)] // Ward_03's CreeperAwake: on no sync list, nothing to send
    public void A_saved_bool_the_games_fsm_writes_goes_to_the_other_games(bool synced, bool expected) =>
        Assert.Equal(expected, PersistentApply.SendsFsmWrite(synced));

    [Theory]
    [InlineData(true, true, true)]    // Hang_04's cracked tile, held before the win: hang04Battle now set, the game saves it
    [InlineData(true, false, false)]  // still before the win: the game alone keeps nothing yet
    [InlineData(false, true, false)]  // nothing held: its change went out when it came
    public void A_held_change_goes_out_once_the_game_saves_it(bool held, bool gameSaves, bool expected) =>
        Assert.Equal(expected, PersistentApply.SendsHeld(held, gameSaves));

    [Theory]
    [InlineData(true, false, (int) LeverArrival.Hit)]
    [InlineData(true, true, (int) LeverArrival.Nothing)]
    [InlineData(false, true, (int) LeverArrival.Load)]
    [InlineData(false, false, (int) LeverArrival.Load)]
    public void A_lever_turned_on_elsewhere_plays_its_own_hit_once(bool arriving, bool activated, int action) {
        Assert.Equal((LeverArrival) action, PersistentApply.ForLever(arriving, activated));
    }

    // (0.7 sounds A, NOTES 1722) Shellwood_02's pressure plate: the other game's value loaded it, and its gate snapped
    // open with none of its 2.4 s opening animation or sound (NOTES 531)
    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, false, true, false)]
    public void A_plate_pressed_elsewhere_plays_its_own_press_here(bool arriving, bool activated, bool live, bool plays) {
        Assert.Equal(plays, PersistentApply.PressesPlate(arriving, activated, live));
    }

    // The Bellshrine: the other game's value loaded its sequence returning, which jumped it to its last state (its
    // lever's hit had set the complete bool), none of the sequence shown (probe_bell_sequence)
    [Theory]
    [InlineData(2, 1, true, (int) SequenceArrival.Play)]
    [InlineData(2, 2, true, (int) SequenceArrival.Nothing)]
    [InlineData(2, 3, true, (int) SequenceArrival.Nothing)]
    [InlineData(2, 1, false, (int) SequenceArrival.Load)]
    public void A_sequence_moved_on_elsewhere_plays_its_states_here(int arriving, int current, bool live, int action) {
        Assert.Equal((SequenceArrival) action, PersistentApply.ForSequence(arriving, current, live));
    }

    // Bone_04's Bone Gate saves itself open as its sequence starts: the other game's value came while this game's
    // gate was still in its lever's delay and loaded it open mid-way
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void A_gate_its_own_lever_is_opening_is_left_to_it(bool arriving, bool leverOn, bool left) {
        Assert.Equal(left, PersistentApply.LeftToItsLever(arriving, leverOn));
    }

    // (0.7 sounds A, E7) Greymoor_06's drop platform is saved by its child lever: the arrived value's DROP dropped the
    // other game's at once, about 1 s before the doer's, whose lever waits its delay first (probe_greymoor_plat)
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void A_lever_that_saves_its_platform_plays_its_own_hit(bool ownLever, bool childLeverSaves, bool plays) {
        Assert.Equal(plays, PersistentApply.PlaysItsLever(ownLever, childLeverSaves));
    }

    // (0.7 sounds A, E7, the project's ruling) only a live arrival waits the lever's delay: one with the join's
    // snapshot is a load (the platform fell long ago)
    [Theory]
    [InlineData(true, false, false, (int) LeverArrival.Hit)]
    [InlineData(true, false, true, (int) LeverArrival.Load)]
    [InlineData(true, true, false, (int) LeverArrival.Nothing)]
    [InlineData(false, false, false, (int) LeverArrival.Load)]
    public void A_child_lever_value_with_the_join_is_loaded_without_its_delay(bool arriving, bool activated,
        bool joining, int action) {
        Assert.Equal((LeverArrival) action, PersistentApply.ForChildLever(arriving, activated, joining));
    }

    // Bone_18's arena: each game's win reached the other as its saved value, whose load completes an arena at once with
    // a quick gate open, so the host's game, already in its own end, opened its gates 4 s early (probe_arena_end)
    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    public void An_arena_running_or_ending_here_is_left_to_its_own_end(bool arriving, bool started, bool completed,
        bool left) {
        Assert.Equal(left, PersistentApply.LeftToItsArena(arriving, started, completed));
    }

    // Greymoor_16's plank wall: the friend's break reached the host's game as its value, which set only isBroken, so
    // the wall stood with its solid there (NOTES 515)
    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, false, true, false)]
    public void A_live_breakable_broken_elsewhere_breaks_here(bool arriving, bool broken, bool live, bool breaks) {
        Assert.Equal(breaks, PersistentApply.ForBreakable(arriving, broken, live));
    }

    // (0.6 world A) Clover_03's Clover_Silk_Pod: the friend's nail broke it, the host's game had only the arrived value,
    // whose load hid it with its destroyed flag still false, so leaving the room saved it whole there (enemies A's
    // sweep: the host's False, the friend's True)
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void A_silk_pod_broken_elsewhere_breaks_here(bool arriving, bool destroyed, bool breaks) {
        Assert.Equal(breaks, PersistentApply.ForSilkPod(arriving, destroyed));
    }

    // Bone_04's Shell Shard Fossil Tiny Front (2): the friend's hit reached the host's game as its value before the copy
    // of the friend's swing, whose load broke it there with no break shake or sound
    [Theory]
    [InlineData(0, 1, true, true)]
    [InlineData(1, 2, true, true)]
    [InlineData(1, 1, true, false)]
    [InlineData(2, 1, true, false)]
    [InlineData(0, 1, false, false)]
    public void A_holder_hit_elsewhere_plays_its_hits_here(int arriving, int hitsLeft, bool live, bool plays) {
        Assert.Equal(plays, PersistentApply.ForHolder(arriving, hitsLeft, live));
    }

    // Bone_01c's rosary_string_small_half (1): the friend's hit reached the host's game as its value before the copy
    // of the friend's swing, whose load hid the beads there with no fling (Task 12, run 2026-11-10_023548)
    [Theory]
    [InlineData(1, 0, true, true)]
    [InlineData(2, 0, true, true)]
    [InlineData(1, 1, true, false)]
    [InlineData(0, 1, true, false)]
    [InlineData(1, 0, false, false)]
    public void A_cache_hit_elsewhere_is_owed_its_hits_here(int arriving, int state, bool live, bool owed) {
        Assert.Equal(owed, PersistentApply.ForCache(arriving, state, live));
    }

    // Bay_Ship_07's silk barrel: the other game's count of the copied swing came back to the doer's, 0 hits left on 0, and
    // its load brought out the plain barrel there only (run 2026-12-26_123200-pair2)
    [Theory]
    [InlineData(3, 3, true, true)]
    [InlineData(1, 2, true, true)]
    [InlineData(3, 2, true, false)]
    [InlineData(3, 3, false, false)]
    public void Hits_this_game_already_took_load_nothing(int arriving, int hits, bool live, bool has) {
        Assert.Equal(has, PersistentApply.HasHits(arriving, hits, live));
    }

    // Dock_02's Song Shard Barrel: the following game's own DF Lava Rock took it 2 to 1 in all three orders, and that game
    // sent it (Task 12, runs 2026-11-14_013330-world-pair3 to 5); the game that runs the room keeps its rocks' hits
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    public void A_world_hit_on_a_struck_thing_counts_only_where_the_room_runs(bool world, bool sceneHost, bool alone,
        bool skips) {
        Assert.Equal(skips, PersistentApply.SkipsHit(world, sceneHost, alone));
    }

    // Review Focus 4: both players strike one thing in the same moment. Each game takes its hero's hit and the copy of the
    // other's (a player's, so it counts in a following game too); the value each sends then plays nothing in the other.
    // The real count (two hits) is kept, never both games' hits added (four).
    [Fact]
    public void Both_players_striking_at_once_keep_the_real_count() {
        foreach (var sceneHost in new[] { true, false }) {
            var hitsLeft = 3;
            var state = 0;
            for (var hit = 0; hit < 2; hit++) {
                if (PersistentApply.SkipsHit(false, sceneHost, false)) continue;
                hitsLeft--;
                state++;
            }

            Assert.Equal(1, hitsLeft);
            Assert.Equal(2, state);
            Assert.False(PersistentApply.ForHolder(hitsLeft, hitsLeft, true));
            Assert.False(PersistentApply.ForCache(state, state, true));
        }
    }
}
