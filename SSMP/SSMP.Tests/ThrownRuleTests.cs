using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7.4 (NOTES 4080, 4081): what an enemy flings is followed without a list, and a needle's knock is told
public class ThrownRuleTests {
    private static bool Follows(string name, bool ofEnemy = true, bool body = true, bool hurts = true) =>
        ThrownRule.Follows(name, ofEnemy, body, hurts);

    [Fact]
    public void A_flung_thing_that_can_hurt_is_followed() => Assert.True(Follows("Swamp Muckman Dart(Clone)"));

    [Fact]
    public void One_that_only_holds_a_hero_is_followed() => Assert.True(Follows("Slab Fly Glob(Clone)", hurts: false));

    [Fact]
    public void Spatter_and_currency_are_not() {
        Assert.False(Follows("Blood Particle(Clone)", hurts: false));
        Assert.False(Follows("Geo Small(Clone)", hurts: false));
    }

    [Fact]
    public void A_blast_with_no_body_is_not() => Assert.False(Follows("Swamp Muckman_Dart_Explosion(Clone)", body: false));

    [Fact]
    public void What_no_enemy_flung_is_not() => Assert.False(Follows("Tool Straight Pin(Clone)", ofEnemy: false));

    [Fact]
    public void A_knock_on_a_thing_still_as_the_striker_saw_it_is_taken() =>
        Assert.True(ThrownRule.TakesKnock(state: 2, seenState: 2, knocks: 0, seenKnocks: 0));

    [Fact]
    public void A_second_player_s_knock_on_the_same_flight_is_not_taken() =>
        Assert.False(ThrownRule.TakesKnock(state: 2, seenState: 2, knocks: 1, seenKnocks: 0));

    [Fact]
    public void A_knock_that_comes_after_it_broke_is_not_taken() =>
        Assert.False(ThrownRule.TakesKnock(state: 5, seenState: 2, knocks: 0, seenKnocks: 0));

    [Fact]
    public void A_later_knock_is_taken_too() =>
        Assert.True(ThrownRule.TakesKnock(state: 2, seenState: 2, knocks: 1, seenKnocks: 1));

    [Fact]
    public void The_strikers_copy_flies_by_itself_until_the_hosts_word() {
        Assert.True(ThrownRule.AwaitsWord(hostKnocks: 0, seenKnocks: 0, sameState: true, since: 0.1f, roundTrip: 0.1f));
        Assert.False(ThrownRule.AwaitsWord(1, 0, true, 0.1f, 0.1f)); // taken, or another player's was
        Assert.False(ThrownRule.AwaitsWord(0, 0, false, 0.1f, 0.1f)); // it broke there first
    }

    [Fact]
    public void One_that_stuck_here_is_not_sent_flying_again_by_the_word_that_its_knock_was_taken() {
        Assert.False(ThrownRule.GivesAgain(hostKnocks: 1, seenKnocks: 0));
        Assert.True(ThrownRule.GivesAgain(0, 0)); // not taken: it follows as before the knock
        Assert.False(ThrownRule.GivesAgain(0, 255)); // the count runs over at 256
    }

    [Fact]
    public void A_second_knock_waits_through_the_hosts_older_words() {
        Assert.True(ThrownRule.AwaitsWord(0, 1, true, 0.1f, 0.1f));
        Assert.True(ThrownRule.AwaitsWord(1, 1, true, 0.1f, 0.1f));
        Assert.False(ThrownRule.AwaitsWord(2, 1, true, 0.1f, 0.1f));
        Assert.False(ThrownRule.AwaitsWord(0, 255, true, 0.1f, 0.1f)); // the count runs over at 256
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(0.15f, 0.5f)]
    [InlineData(0.3f, 0f)]
    [InlineData(9f, 0f)]
    public void It_falls_back_in_step_little_by_little(float since, float left) =>
        Assert.Equal(left, ThrownRule.LeadLeft(since, 50f), 3);

    [Fact]
    public void It_leads_no_more_once_the_hosts_has_landed() => Assert.Equal(0f, ThrownRule.LeadLeft(0.1f, 0f));

    [Theory]
    [InlineData(1.4f, 0f, 1f)]
    [InlineData(1.4f, 0.05f, 0.368f)]
    [InlineData(0.5f, 0.05f, 0.368f)]
    [InlineData(3.1f, 0f, 0f)]
    public void One_a_little_off_is_eased_into_place_and_one_far_off_put_there(float off, float frame, float left) =>
        Assert.Equal(left, ThrownRule.OffLeft(off, frame), 3);

    /// <summary>Eased, a pin (ThrownComponent.PlacedOnly) trailed 65 to 90 ms behind for its whole flight.</summary>
    [Fact]
    public void A_copy_with_no_speed_of_its_own_is_put_where_the_host_s_is() =>
        Assert.Equal(0f, ThrownRule.OffLeft(0.5f, 1f / 60f, flies: false));

    [Fact]
    public void And_goes_back_to_following_when_no_word_comes() {
        Assert.False(ThrownRule.AwaitsWord(0, 0, true, 0.5f, 0.1f));
        Assert.True(ThrownRule.AwaitsWord(0, 0, true, 0.5f, 0.4f));
    }

    [Fact]
    public void Harmless_by_its_box_or_by_its_amount_travels_as_it_is() {
        Assert.Equal((1, true), ThrownRule.Hurt(ThrownRule.PackHurt(1, true)));
        Assert.Equal((1, false), ThrownRule.Hurt(ThrownRule.PackHurt(1, false)));
        Assert.Equal((0, true), ThrownRule.Hurt(ThrownRule.PackHurt(0, true)));
        Assert.Equal((127, true), ThrownRule.Hurt(ThrownRule.PackHurt(999, true)));
    }

    [Theory]
    [InlineData(true, "Break", true)]
    [InlineData(true, "Recycle", true)]
    [InlineData(false, "Wait", true)] // back in the pool already
    [InlineData(true, "Wait", false)] // it hurt as it grew, and stays
    [InlineData(true, "Active", false)]
    [InlineData(true, null, false)]
    public void A_spike_has_broken(bool active, string? state, bool broke) => Assert.Equal(broke, ThrownRule.Broke(active, state));

    [Theory]
    [InlineData(0f, 0f, true)]
    [InlineData(0.01f, 0.05f, true)] // a body on the ground is never quite still
    [InlineData(0.3f, 0f, false)]
    [InlineData(0f, 5f, false)]
    public void Lies_still(float moved, float speed, bool still) => Assert.Equal(still, ThrownRule.Still(moved, speed));

    [Fact]
    public void What_lies_still_is_sent_seldom_but_before_its_copy_stops_waiting() {
        Assert.Equal(0.07f, ThrownRule.SendEvery(false, 3, 60f, 0.07f));
        Assert.InRange(ThrownRule.SendEvery(true, 3, 60f, 0.07f), 0.3f, ThrownPrediction.MaxWait / 2);
    }

    [Fact]
    public void A_fast_one_is_not_off_its_way_for_a_physics_step() {
        Assert.True(ThrownRule.MayBeOff(0.5f, 40f, 0.02f) >= 0.8f);
        Assert.True(ThrownRule.MayBeOff(0.5f, 40f, 0.02f) < 80f * 0.02f); // one that turned back is told within a frame or two
        Assert.Equal(0.5f, ThrownRule.MayBeOff(0.5f, 0f, 0.02f));
    }

    [Fact]
    public void Two_updates_read_early_and_late_in_a_physics_step_tell_one_way() {
        // 52 units a second, steps at 1.00 and 1.02: read at 1.001 and at 1.019 the body stands at the same place
        var early = 52f * ThrownRule.PastStep(true, 1.001f, 1f, 0.02f);
        var late = 52f * ThrownRule.PastStep(true, 1.019f, 1f, 0.02f);
        Assert.Equal(52f * 0.018f, late - early, 3);
        Assert.Equal(0f, ThrownRule.PastStep(true, 1.01f, 1f, 0.02f), 3); // on average where the host's is shown
        Assert.Equal(0f, ThrownRule.PastStep(false, 1.019f, 1f, 0.02f));
    }

    [Fact]
    public void One_in_flight_goes_ten_times_a_second_and_a_lost_word_that_it_stopped_is_said_again_as_soon() {
        Assert.Equal(0.1f, ThrownRule.SendEvery(true, 0, 60f, 0.07f));
        Assert.Equal(0.1f, ThrownRule.SendEvery(true, 2, 60f, 0.07f));
    }

    [Fact]
    public void A_player_who_comes_in_is_told_of_it_at_the_usual_pace() {
        Assert.Equal(0.07f, ThrownRule.SendEvery(true, 3, 1f, 0.07f));
    }

    [Fact]
    public void One_out_as_a_clash_freezes_the_scene_hosts_game_goes_out_as_standing() {
        Assert.True(ThrownRule.Stands(true, 0f));
        Assert.False(ThrownRule.Stands(true, 0.4f)); // on its way back up: it moves
        Assert.False(ThrownRule.Stands(true, 1f));
        Assert.False(ThrownRule.Stands(false, 0f)); // a listed one: as before
    }

    [Fact]
    public void One_flying_in_the_ground_is_not_stopped_there() {
        Assert.True(ThrownRule.Meets(true, 0.3f));
        Assert.False(ThrownRule.Meets(true, 0f)); // the scene host's was there already
        Assert.False(ThrownRule.Meets(false, 1f));
    }

    [Fact]
    public void A_lags_way_at_a_swords_speed_is_eased_back() =>
        Assert.InRange(ThrownRule.OffLeft(2.5f, 1f / 60), 0.6f, 0.9f); // 30 units a second: it snapped back 2 units

    [Fact]
    public void One_that_stands_is_said_as_it_begins_and_ends_and_again_meanwhile() {
        Assert.True(ThrownRule.SaysStands(true, false, 5f));
        Assert.False(ThrownRule.SaysStands(true, true, 0.05f));
        Assert.True(ThrownRule.SaysStands(true, true, 0.1f)); // the first word may be lost
        Assert.True(ThrownRule.SaysStands(false, true, 0.05f));
        Assert.False(ThrownRule.SaysStands(false, false, 5f));
    }

    [Fact]
    public void A_copy_told_to_fly_before_its_script_let_its_body_go_flies() {
        Assert.True(ThrownRule.LetsFly(true, false, 0f));
        Assert.False(ThrownRule.LetsFly(true, false, float.NaN)); // the scene host's is held too
        Assert.False(ThrownRule.LetsFly(true, true, 0f)); // it landed here
        Assert.False(ThrownRule.LetsFly(false, false, 0f));
    }

    [Fact]
    public void A_copy_that_lands_with_the_hosts_landing_in_hand_waits_for_no_further_word() {
        Assert.False(ThrownRule.WaitsForWord(flung: true, hostSpeed: 0f));
        Assert.True(ThrownRule.WaitsForWord(true, 30f)); // the word in hand is from its flight
        Assert.True(ThrownRule.WaitsForWord(false, 0f)); // not the rule's: as before
    }

    [Fact]
    public void One_that_burst_or_stuck_is_told_at_once() {
        Assert.True(ThrownRule.Lands(true, true, false));
        Assert.False(ThrownRule.Lands(true, false, false)); // told already
        Assert.False(ThrownRule.Lands(true, true, true)); // still in flight
        Assert.False(ThrownRule.Lands(false, true, false)); // not the rule's
    }

    /// <summary>One flung as the room is left froze in the other game until the room changed hands.</summary>
    [Fact]
    public void One_flung_as_this_game_leaves_the_room_is_each_games_own() {
        Assert.True(ThrownRule.Numbers(leaving: false));
        Assert.False(ThrownRule.Numbers(leaving: true));
    }

    /// <summary>Its ground throw stepped back up to 2.0 units on the other screen, its air and wall throws 0.24 at most.</summary>
    [Fact]
    public void The_Coral_Hunters_ground_sickle_is_a_flung_one_too() {
        Assert.True(ThrownRule.FlungAfter("Coral Hunter Sickle(Clone)"));
        Assert.True(ThrownRule.FlungAfter("Coral Hunter Sickle"));
        Assert.False(ThrownRule.FlungAfter("Coral Hunter(Clone)"));
        Assert.False(ThrownRule.FlungAfter("Hunter Child Sickle(Clone)")); // its script flings it: known without a name
        Assert.False(ThrownRule.FlungAfter("Clover Dancer Sickle(Clone)"));
    }
}
