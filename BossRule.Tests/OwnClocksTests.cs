using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.4 world Task 16: Greymoor's windmill cogs and Dock_16's lava waterfall sets run on each game's own clock from room
// load (probe_own_clock: the cogs 120 to 144 degrees apart at -23 deg/s, the lava loops up to 1.2 s apart, a 1 s freeze
// of either game moving them again). The game that comes in later takes the scene host's phase; a freeze resends it.
public class OwnClocksTests {
    [Fact]
    public void The_cogs_and_the_lava_sets_are_followed_and_nothing_else() {
        Assert.Equal(OwnClocks.Kind.Animator, OwnClocks.KindOf("Greymoor_windmill_cog", ""));
        Assert.Equal(OwnClocks.Kind.Animator, OwnClocks.KindOf("Greymoor_windmill_cog (1)", ""));
        Assert.Equal(OwnClocks.Kind.Animator, OwnClocks.KindOf("pirate_ship_bg_cannon (3)", ""));
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("Lava_Waterfall Set (2)", "Control"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Lava_Waterfall Set", "FSM"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Lava_Waterfall L", "Control"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Drop Bell (2)", "Control"));
    }

    // (0.7.3) Bay_Ship_07: 52 flame vents on four TimedTickers (2.6 s, the top left's 1.8 s), each game's from its own
    // player's entry: 1.07 s apart
    [Fact]
    public void The_flame_vents_are_followed_by_their_ticker() {
        Assert.Equal(OwnClocks.Kind.Ticker, OwnClocks.KindOf("flame vent sequence bot R", ""));
        Assert.Equal(OwnClocks.Kind.Ticker, OwnClocks.KindOf("flame vent sequence top L", ""));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("flame vent sequence mid", "Control"));  // only its sounds
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("galleon_flame_vent (3)", ""));
    }

    // (0.7.3) the Bay's sea, with its boats and decks on it: one 12 s curve from each game's own entry, a boat up to about
    // 1 unit higher in one game. The storm island's rising sea is SeaFollow's
    [Fact]
    public void The_bays_sea_is_followed_and_the_rising_one_left_alone() {
        Assert.Equal(OwnClocks.Kind.Ticker, OwnClocks.KindOf("Ocean Parent", ""));
        Assert.Equal(OwnClocks.Kind.Ticker, OwnClocks.KindOf("Ocean Parent fast flow galleon Variant (4)", ""));
        Assert.Equal(OwnClocks.Kind.Ticker, OwnClocks.KindOf("Ocean Set Parent", ""));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Ocean Parent Hazard", ""));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Ocean Parent fast flow", "Control"));
    }

    [Theory]
    [InlineData(0.4f, 1.47f, 2.6f, true)]    // the recorded 1.07 s
    [InlineData(0.4f, 0.45f, 2.6f, false)]
    [InlineData(2.58f, 0.02f, 2.6f, false)]  // the same moment, either side of a tick
    [InlineData(0.1f, 2.9f, 2.6f, true)]     // aged past the tick: 0.3 s into the next
    public void A_ticker_is_apart_by_its_place_between_ticks(float mine, float theirs, float delay, bool apart) =>
        Assert.Equal(apart, OwnClocks.TickApart(mine, theirs, delay));

    // (0.7.1 looks, S30) Song_11's ticker: 1.5 s a tick; a followed swing lasts 1.425 s and changes at 0.7125 s
    [Theory]
    [InlineData(0f, 0.7875f)]     // the change then comes 1.5 s after the scene host's last
    [InlineData(0.025f, 0.7625f)] // a word half of a 50 ms round trip old
    [InlineData(1f, 0f)]          // a word held up past the swing's start: at once
    public void A_followed_platform_swings_from_the_scene_hosts_last_change(float age, float wait) =>
        Assert.Equal(wait, OwnClocks.SwingIn(1.5f, age), 4);

    [Theory]
    [InlineData(true, 0.05f, true)]
    [InlineData(true, -0.1f, true)]   // a little ahead
    [InlineData(true, 0.25f, true)]   // caught up over the next swings
    [InlineData(true, 0.57f, false)]  // the first lag run's friend first case: 0.21 s apart 9 s later
    [InlineData(false, 0.05f, false)] // the other way
    public void A_followed_platform_far_behind_waits_a_swing_out(bool same, float late, bool swings) =>
        Assert.Equal(swings, OwnClocks.Swings(same, late));

    [Theory]
    [InlineData(true, 0.1f, true)]
    [InlineData(false, 0.1f, false)]
    [InlineData(false, 3.0f, false)]  // one word lost
    [InlineData(false, 4.0f, true)]   // the scene host's game gone or standing still
    [InlineData(false, float.PositiveInfinity, true)]  // none yet
    public void A_followed_ticker_ticks_alone_only_with_no_word(bool sceneHost, float sinceWord, bool alone) =>
        Assert.Equal(alone, OwnClocks.TicksAlone(sceneHost, sinceWord, 1.5f));

    [Fact]
    public void Organ_01s_steam_timer_and_columns_are_followed_as_loops() {
        // probe_organ_steam (b-organ-p1.log): the timer's Control loop of Waits sends the STEAM events; each column's
        // Control only answers them
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("Exhaust Column Timer (1)", "Control"));
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("Exhaust Column New (2)", "Control"));
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("Exhaust Column New", "Control"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Exhaust Column New", "steam_slash_effect"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Shake Region Down", "Shaker"));
    }

    [Fact]
    public void The_understores_steam_vents_are_followed_as_loops() {
        // 0.5 World B's UNDERSTORE walk: Under_11's vent Damagers up to 17.8 units apart in 40 to 63 of 65 to 73 reads;
        // each vent's Control is its own loop of Waits (Idle, Antic, Attack, Re-Idle), the short and single ones too
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("steam_vent (3)", "Control"));
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("steam_vent_short", "Control"));
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("steam_vent_single (2)", "Control"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("steam_vent", "Screen Shake"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("steam_vent", "steam_slash_effect"));
    }

    [Fact]
    public void Song_10s_steam_timer_and_columns_are_followed_as_loops() {
        // 0.5 World A's CITY_OF_SONG walk: Song_10's Steam Column Damagers up to 29 units apart in 20 of 1010 to 1060
        // reads, both orders; probe_organ_steam: the timer's Control loop (Steam On, Steam Off, Hero In Range?, Start
        // Pause) sends STEAM ON and OFF to each column's Control, which only answers them (Organ_01's shape), 0.85 s apart
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("Steam Column Timer", "Control"));
        Assert.Equal(OwnClocks.Kind.Loop, OwnClocks.KindOf("Steam Column (3)", "Control"));
        Assert.Equal(OwnClocks.Kind.None, OwnClocks.KindOf("Steam Column Parent", ""));
    }

    [Fact]
    public void A_loop_with_no_wait_is_apart_by_its_state_alone() {
        Assert.False(OwnClocks.LoopApart("Up On", null, "Up On", 0.4f));  // a lead added to nothing
        Assert.True(OwnClocks.LoopApart("Up On", null, "Up Off", 0f));
        Assert.True(OwnClocks.LoopApart("Down", 0.1f, "Down", 0.6f));     // a timed loop as before
        Assert.False(OwnClocks.LoopApart("Down", 0.50f, "Down", 0.55f));
    }

    [Fact]
    public void A_phase_word_reads_back_whatever_the_culture() {
        var word = OwnClocks.Word("Greymoor_windmill_cog (1)", "-1520474871", 3.25f);
        Assert.True(OwnClocks.TryParse(word, out var path, out var state, out var value));
        Assert.Equal("Greymoor_windmill_cog (1)", path);
        Assert.Equal("-1520474871", state);
        Assert.Equal(3.25f, value);
        Assert.DoesNotContain(",", word);
        Assert.False(OwnClocks.TryParse("no bars here", out _, out _, out _));
        Assert.False(OwnClocks.TryParse(OwnClocks.Ask, out _, out _, out _));
    }

    [Fact]
    public void A_turning_cog_is_apart_only_by_its_place_in_the_cycle() {
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Animator, "1", 0.995f, "1", 1.005f)); // the cycle's wrap
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Animator, "1", 7.40f, "1", 2.41f));  // whole cycles apart
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Animator, "1", 0.30f, "1", 0.70f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Animator, "1", 0.30f, "2", 0.30f));
    }

    [Fact]
    public void A_lava_loop_is_apart_by_its_state_or_its_time_in_it() {
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Loop, "Lava 2", 1.00f, "Lava 2", 1.05f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Loop, "Lava 2", 1.00f, "Lava 2", 1.30f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Loop, "Lava 2", 1.00f, "Lava 3", 1.00f));
    }

    [Fact]
    public void A_lava_hazard_is_a_burst_and_its_state_reads_back() {
        Assert.Equal(OwnClocks.Kind.Burst, OwnClocks.KindOf("Lava_waterfall_hazard 3", ""));
        var on = OwnClocks.BurstState(true, -1520474871, 1.25f, 3, 2.5f);
        Assert.True(OwnClocks.TryBurst(on, out var hash, out var timer, out var flip, out var length));
        Assert.Equal(-1520474871, hash);
        Assert.Equal(1.25f, timer);
        Assert.Equal(3, flip);
        Assert.Equal(2.5f, length);
        Assert.DoesNotContain("|", on);
        Assert.Equal("off", OwnClocks.BurstState(false, 5, 1f, 0, 2.5f));
        Assert.False(OwnClocks.TryBurst("off", out _, out _, out _, out _));
    }

    [Fact]
    public void A_burst_is_apart_by_being_on_in_one_game_only_or_by_its_time_left() {
        var at = (float t) => OwnClocks.BurstState(true, 7, t, 0, 2.5f);
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Burst, "off", 0f, "off", 0f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, "off", 0f, at(1.0f), 0.5f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, at(1.0f), 0.5f, "off", 0f));
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Burst, at(1.00f), 0.500f, at(1.01f), 0.495f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, at(1.00f), 0.50f, at(1.05f), 0.48f));  // 2 units of a lava fall
        // its off-timer in step, its Animator a freeze frame's 0.33 s ahead (run 6): apart by its place in its fall
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, at(2.00f), 0.20f, at(2.00f), 0.336f));
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Burst, at(2.00f), 0.330f, at(2.00f), 0.336f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, at(1.0f), 0.5f, at(1.6f), 0.3f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, at(1.0f), 0.5f, OwnClocks.BurstState(true, 8, 1.0f, 0, 2.5f), 0.5f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, at(1.0f), 0.5f, OwnClocks.BurstState(true, 7, 1.0f, 1, 2.5f), 0.5f));  // mirrored
    }

    [Fact]
    public void A_burst_off_here_is_not_started_by_a_word_with_no_time_left() {
        // the host's word at its fall's end ("1.011 of its fall as sent, -0.04 s left; its own off") turned the
        // copy's burst on for about a frame (own_clock run 2026-12-10_165124, NOTES 1948)
        var at = (float t) => OwnClocks.BurstState(true, 7, t, 0, 2.5f);
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Burst, "off", 0f, at(-0.04f), 1.011f));
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Burst, "off", 0f, at(0f), 1.0f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, "off", 0f, at(0.05f), 0.98f));
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, at(1.0f), 0.5f, at(-0.04f), 1.011f));  // on here: still ended
    }

    [Fact]
    public void A_word_older_than_the_newest_received_for_its_path_is_older() {
        // run 2026-12-10_181020: hazard 5's "off" stamped 189.794 landed after its "on" stamped 189.921
        var stamps = new NewestStamps();
        Assert.False(stamps.Older("Set/hazard 5", 189.921f, out _));
        Assert.True(stamps.Older("Set/hazard 5", 189.794f, out var newest));
        Assert.Equal(189.921f, newest);
        Assert.False(stamps.Older("Set (2)/hazard 5", 189.794f, out _));  // another path: its own newest
        Assert.False(stamps.Older("Set/hazard 5", 189.921f, out _));  // a tell's words share one stamp: equal is not older
        Assert.False(stamps.Older("Set/hazard 5", float.NaN, out _));  // unstamped: taken as before
        Assert.False(stamps.Older("Set/hazard 5", 190.5f, out _));
        Assert.True(stamps.Older("Set/hazard 5", 190.0f, out _));
    }

    [Fact]
    public void A_new_scene_hosts_first_words_are_never_older() {
        var stamps = new NewestStamps();
        Assert.False(stamps.Older("Set/hazard 5", 500f, out _));
        stamps.Clear();  // room entry, or the scene host changed
        Assert.False(stamps.Older("Set/hazard 5", 120f, out _));
        // no event (the scene host passed between two other games): a word more than NewClockS older is another clock
        Assert.False(stamps.Older("Set/hazard 5", 120f - NewestStamps.NewClockS - 0.5f, out _));
        Assert.True(stamps.Older("Set/hazard 5", 120f - NewestStamps.NewClockS - 0.6f, out _));
    }

    [Fact]
    public void A_bursts_flip_is_its_scales_signs() {
        Assert.Equal(0, OwnClocks.FlipOf(1f, 1f));
        Assert.Equal(1, OwnClocks.FlipOf(-1f, 1f));
        Assert.Equal(2, OwnClocks.FlipOf(1f, -0.5f));
        Assert.Equal(3, OwnClocks.FlipOf(-2f, -1f));
    }

    [Fact]
    public void A_phase_is_set_ahead_by_half_the_round_trip_up_to_a_limit() {
        Assert.Equal(0.03f, OwnClocks.Lead(0.06f), 3);
        Assert.Equal(0f, OwnClocks.Lead(-1f));
        Assert.Equal(0.5f, OwnClocks.Lead(5f), 3);
    }

    // (0.7 looks, NOTES 2090) the first-in scene host, still asking while alone, took a newcomer's own burst words as its
    // clock (own_clock run 2026-12-10_153819, lead 0.316 s): only a game that is not the scene host takes a phase
    [Fact]
    public void Only_a_game_that_is_not_the_scene_host_takes_a_phase() {
        Assert.True(OwnClocks.Takes(false));
        Assert.False(OwnClocks.Takes(true));
    }

    // (0.7 looks, NOTES 2090 and 2091) a newcomer's first ask can reach the server before its own entry, which then drops
    // the whole answer (own_clock at lag 50, Dock_16 host first), and a first answer can come late (a resend: 0.277 s),
    // which skews the clock offset: it counts itself answered only on the scene host's pongs, three of them (the quickest
    // sets the offset), not on the first phase word it takes
    [Fact]
    public void A_game_counts_itself_answered_after_three_pongs() {
        Assert.False(OwnClocks.Answered(0));
        Assert.False(OwnClocks.Answered(1));  // one pong alone, however quick, is not the answer
        Assert.False(OwnClocks.Answered(2));
        Assert.True(OwnClocks.Answered(3));
        Assert.True(OwnClocks.Answered(4));
    }

    // past its asks (AskForS after it came in) short of three pongs: the fallback, said once
    [Fact]
    public void No_answer_is_said_once_its_asks_are_over_short_of_three_pongs() {
        Assert.True(OwnClocks.NoAnswer(0, 5.1f));
        Assert.True(OwnClocks.NoAnswer(2, 5.1f));
        Assert.False(OwnClocks.NoAnswer(0, 4.9f));
        Assert.False(OwnClocks.NoAnswer(3, 9f));
    }

    // (0.7 looks, NOTES 2091) the slow first answer (own_clock 2026-12-10_160726: a pong resent after a drop, 0.33 s):
    // its clock offset is kept only until a quicker pong comes, so the offset is the quickest pong's
    [Fact]
    public void The_clock_offset_is_the_quickest_pongs() {
        var best = float.PositiveInfinity;
        var offset = 0f;
        // the other game's clock 10 s ahead; the first pong 0.33 s (it waited 0.25 s on the way back), then 0.06 s, 0.05 s
        foreach (var (askedAt, answeredAt, theirAt) in new[] { (100f, 100.33f, 110.04f), (100.5f, 100.56f, 110.53f), (101f, 101.05f, 111.025f) }) {
            if (!OwnClocks.Quicker(answeredAt - askedAt, best)) continue;
            best = answeredAt - askedAt;
            offset = OwnClocks.Offset(askedAt, answeredAt, theirAt);
        }
        Assert.Equal(0.05f, best, 3);
        Assert.Equal(10f, offset, 3);
        Assert.Equal(9.875f, OwnClocks.Offset(100f, 100.33f, 110.04f), 3);  // the slow one's: 0.125 s off
        Assert.False(OwnClocks.Quicker(-0.01f, float.PositiveInfinity));  // a pong to an ask from before this room
        Assert.False(OwnClocks.Quicker(0.06f, 0.05f));
        // asked and answered inside one long frame, whose clock stands still: no round trip (0.24 s off, the gate's ships_fly)
        Assert.False(OwnClocks.Quicker(0f, float.PositiveInfinity));
    }

    [Fact]
    public void A_phase_word_is_moved_ahead_by_the_lead_before_it_is_compared() {
        Assert.Equal(("Lava 2", 0.56f), Round(OwnClocks.Ahead(OwnClocks.Kind.Loop, "Lava 2", 0.5f, 0.06f, 0f)));
        Assert.Equal(("123", 0.55f), Round(OwnClocks.Ahead(OwnClocks.Kind.Animator, "123", 0.5f, 0.1f, 2f)));
        Assert.Equal((OwnClocks.Off, 0f), OwnClocks.Ahead(OwnClocks.Kind.Burst, OwnClocks.Off, 0f, 0.05f, 0f));
        var (state, value) = OwnClocks.Ahead(OwnClocks.Kind.Burst, OwnClocks.BurstState(true, 7, 2.0f, 1, 2.5f), 0.2f, 0.05f, 0f);
        Assert.True(OwnClocks.TryBurst(state, out var hash, out var left, out var flip, out var length));
        Assert.Equal((7, 1.95f, 1, 2.5f, 0.22f), (hash, (float)System.Math.Round(left, 3), flip, length, (float)System.Math.Round(value, 3)));
        // the lag run's case: this game's lava fall one lead (0.056 s) behind the scene host's word, as it lands
        var theirs = OwnClocks.BurstState(true, 7, 2.40f, 0, 2.4666667f);
        Assert.False(OwnClocks.Apart(OwnClocks.Kind.Burst, theirs, 0.04f, theirs, 0.04f));
        var now = OwnClocks.Ahead(OwnClocks.Kind.Burst, theirs, 0.04f, 0.056f, 0f);
        Assert.True(OwnClocks.Apart(OwnClocks.Kind.Burst, theirs, 0.04f, now.State, now.Value));
    }

    private static (string, float) Round((string State, float Value) p) => (p.State, (float)System.Math.Round(p.Value, 3));

    [Fact]
    public void A_word_carries_its_send_time_and_lands_at_its_real_age() {
        var text = OwnClocks.Stamp(978.138f, "Lava_Waterfall Set (1)/Lava_waterfall_hazard 5|off|0");
        Assert.True(OwnClocks.TryStamp(text, out var at, out var word));
        Assert.Equal((978.138f, "Lava_Waterfall Set (1)/Lava_waterfall_hazard 5|off|0"), (at, word));
        Assert.True(OwnClocks.TryStamp(OwnClocks.Ask, out var none, out var ask));
        Assert.True(float.IsNaN(none));
        Assert.Equal(OwnClocks.Ask, ask);
        Assert.False(OwnClocks.TryStamp("x@?", out _, out _));
        // the other game's clock 10 s ahead: an ask at 100.0, its pong stamped 110.05, landing at 100.1
        var offset = OwnClocks.Offset(100.0f, 100.1f, 110.05f);
        Assert.Equal(10f, offset, 3);
        // the lag run's late word: sent at its 978.138, landing here at 968.394, is 0.256 s old (not the 0.052 lead)
        Assert.Equal(0.256f, OwnClocks.Age(968.394f, 978.138f, offset), 2);
        Assert.Equal(0f, OwnClocks.Age(968.0f, 978.138f, offset));      // never younger than now
        Assert.Equal(0.5f, OwnClocks.Age(975.0f, 978.138f, offset), 3);  // at most MaxLeadS
    }

    [Fact]
    public void A_game_that_came_in_asks_again_until_it_is_answered_for_a_while() {
        Assert.True(OwnClocks.AsksAgain(false, 1.0f, 0.6f));
        Assert.False(OwnClocks.AsksAgain(true, 1.0f, 0.6f));   // answered
        Assert.False(OwnClocks.AsksAgain(false, 1.0f, 0.2f));  // asked a moment ago
        Assert.False(OwnClocks.AsksAgain(false, 9.0f, 0.6f));  // long in the room: alone there
    }

    [Fact]
    public void Only_a_frame_long_enough_to_move_a_clock_is_a_freeze() {
        Assert.True(OwnClocks.Froze(1.0f));
        Assert.True(OwnClocks.Froze(0.3f));
        Assert.False(OwnClocks.Froze(0.05f));
    }

    [Fact]
    public void A_frame_a_burst_word_waits_out_is_far_shorter_than_a_freeze() {
        Assert.True(OwnClocks.LongFrame(0.177f));  // a test PC's hitch, under the freeze's 0.25 s
        Assert.True(OwnClocks.LongFrame(0.05f));
        Assert.False(OwnClocks.LongFrame(1f / 30f));  // 30 frames a second: a frame's own step, as every word has
    }

    // NOTES 3002 and 3123: a tell on the scene host's long frame is that frame's length old; it waits a frame, once
    [Fact]
    public void A_tell_on_a_long_frame_waits_for_the_next_once() {
        Assert.True(OwnClocks.HoldsTell(0.15f, false));  // own_clock's tell leg: a 150 ms hold
        Assert.False(OwnClocks.HoldsTell(0.15f, true));  // a long frame again after a held one: told
        Assert.False(OwnClocks.HoldsTell(1f / 60f, false));
        Assert.False(OwnClocks.HoldsTell(1f / 30f, false));  // a frame's own step, as every word has
    }

    // NOTES 2945: this game's frame began at 10 s and hitched 0.12 s; the scene host's word went out 0.03 s into it
    [Fact]
    public void A_word_newer_than_its_frame_has_its_real_age_by_the_next() {
        const float offset = 5f, sentAt = 15.03f;
        Assert.Equal(-0.03f, OwnClocks.Uncut(10f, sentAt, offset), 3);
        Assert.Equal(0f, OwnClocks.Age(10f, sentAt, offset));
        Assert.Equal(0.09f, OwnClocks.Uncut(10.12f, sentAt, offset), 3);
        Assert.Equal(0.09f, OwnClocks.Age(10.12f, sentAt, offset), 3);
    }

    // Bay_Armada's ships (0.7.3): a loop of 8 s, stepped 50 times a second
    [Theory]
    [InlineData(100f, 100f)]  // in step
    [InlineData(103f, 100f)]  // behind: faster
    [InlineData(107f, 100f)]  // 7 behind is 1 ahead: slower, never back
    [InlineData(1000f, 0.5f)]  // whole loops are the same place
    public void A_ship_comes_to_the_rooms_time_and_never_jumps(float time, float shown) {
        const float dt = 0.02f, loop = 8f;
        for (var t = 0f; t < 10f; t += dt) {
            var step = OwnClocks.ShipStep(time, shown, loop, dt, false);
            Assert.InRange(step, dt * 0.49f, dt * 1.51f);
            shown += step;
            time += dt;
        }

        Assert.True(Apart(time, shown, loop) < 0.02f, $"{Apart(time, shown, loop)} s apart after 10 s");
    }

    [Fact]
    public void A_ship_nobody_is_near_is_there_at_once() =>
        Assert.True(Apart(103.02f, 100f + OwnClocks.ShipStep(103f, 100f, 8f, 0.02f, true), 8f) < 0.001f);

    private static float Apart(float a, float b, float loop) {
        var off = System.Math.Abs(a - b) % loop;
        return System.Math.Min(off, loop - off);
    }
}
