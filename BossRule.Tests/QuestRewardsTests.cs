using Xunit;

namespace BossRule.Tests;

// (0.3.22) A2: every player in the game gets a quest's full reward (Task 3's reads: the couriers pay a Money Reward,
// Pilgrim Rags and Shiny Bell Goomba a Rosary_Set_Medium, Skull King a Rosary_Set_Large, the rest one-of-a-kind items)
public class QuestRewardsTests {
    [Fact]
    public void A_money_reward_handed_in_in_one_game_is_paid_in_each_other_game() =>
        Assert.True(QuestRewards.PaysOthers("CurrencyCollectable", "Money Reward", unique: false));

    [Fact]
    public void A_rosary_set_reward_is_paid_in_each_other_game() {
        Assert.True(QuestRewards.PaysOthers("CollectableItemBasic", "Rosary_Set_Medium", unique: false));
        Assert.True(QuestRewards.PaysOthers("CollectableItemBasic", "Rosary_Set_Large", unique: false));
        Assert.True(QuestRewards.PaysOthers("CollectableItemBasic", "Rosary_Set_Huge_White", unique: false));  // Giant Gull Hunt (0.7.4)
    }

    [Fact]
    public void A_one_of_a_kind_reward_is_never_paid_again() {
        Assert.False(QuestRewards.PaysOthers("CollectableItemBasic", "Heart Piece", unique: false));
        Assert.False(QuestRewards.PaysOthers("ToolItemBasic", "Longneedle", unique: true));
        Assert.False(QuestRewards.PaysOthers("CurrencyCollectable", "Money Reward", unique: true));
    }

    // (0.4 World B) Ant_04_left's string held a Rosary_Set_Medium: the host's take paid the host 1, the friend None
    // (b-holder2-p2.log, 2026-11-19); the project: pay every player, as a quest's rosary set
    [Fact]
    public void A_rosary_set_taken_from_a_saved_world_pickup_is_paid_in_each_other_game() {
        Assert.True(QuestRewards.PaysOthersPickup("Rosary_Set_Medium", saved: true));
        Assert.True(QuestRewards.PaysOthersPickup("Rosary_Set_Large", saved: true));
        Assert.True(QuestRewards.PaysOthersPickup("Rosary_Set_Huge_Pearl", saved: true));  // Bay_Cave_05 (0.7.4)
    }

    // a pickup with no saved flag (an enemy's drop) is each player's own on their own screen (the money decision)
    [Fact]
    public void An_unsaved_pickup_or_another_item_pays_no_one_else() {
        Assert.False(QuestRewards.PaysOthersPickup("Rosary_Set_Medium", saved: false));
        Assert.False(QuestRewards.PaysOthersPickup("Heart Piece", saved: true));
        Assert.False(QuestRewards.PaysOthersPickup(null, saved: true));
    }

    // (0.7.4) the Sprintmaster's first race paid its runner 120 rosaries and the friend nothing, the race won for both
    // (act1b, 2026-12-29): a set a talk's own script hands out pays every player
    [Fact]
    public void A_rosary_set_a_script_hands_out_is_paid_in_each_other_game() {
        Assert.True(QuestRewards.PaysOthersScript("SavedItemGet", "Rosary_Set_Medium", ["Heart Piece"]));  // the Sprintmaster's race
        Assert.True(QuestRewards.PaysOthersScript("CollectableItemCollect", "Rosary_Set_Large", []));  // the pin gallery, Greyroot
    }

    // a quest board gives its reward by SavedItemGetV2, which its hand-in's note already pays the others
    [Theory]
    [InlineData("SavedItemGetV2", "Rosary_Set_Large")]
    [InlineData("CollectableItemCollect", "Rosary_Set_Small")]  // the rosary machines': bought, and shared
    [InlineData("SavedItemGet", "Heart Piece")]
    [InlineData("SavedItemGet", null)]
    public void A_boards_reward_or_another_item_from_a_script_pays_no_one_else(string action, string? item) =>
        Assert.False(QuestRewards.PaysOthersScript(action, item, []));

    // Giant Gull Hunt paid the friend twice (Checks, 2026-12-30): the tavern's bartender gives his quest's reward by
    // SavedItemGet, 6 s after the hand-in, whose note had paid it
    [Fact]
    public void A_scripts_own_quests_reward_is_left_to_its_hand_in() =>
        Assert.False(QuestRewards.PaysOthersScript("SavedItemGet", "Rosary_Set_Huge_White", [null, "Rosary_Set_Huge_White"]));

    [Fact]
    public void A_quest_with_no_reward_pays_nothing() => Assert.False(QuestRewards.PaysOthers(null, null, unique: false));

    // both_at_once's Pilgrim Rags (2026-11-12): both handed in at once and each game paid the other's note too (2 sets)
    [Fact]
    public void A_game_that_handed_in_the_same_quest_first_skips_the_other_players_note() {
        Assert.Equal(QuestRewards.Payout.Wait, QuestRewards.OnNote(100.5, 100, null));
        Assert.Equal(QuestRewards.Payout.Skip, QuestRewards.OnNote(104, 100, null));
        Assert.Equal(QuestRewards.Payout.Skip, QuestRewards.OnNote(104, 100, 90)); // a put-back of an earlier hand-in
    }

    [Fact]
    public void A_game_whose_hand_in_the_lock_put_back_pays_the_first_players_note() =>
        Assert.Equal(QuestRewards.Payout.Pay, QuestRewards.OnNote(100.5, 100, 100.3));

    // both_at_once's Pilgrim Rags (2026-11-12, after the lock rule): the friend's deposit opened its marker, the
    // host's note paid it meanwhile, and the put-back of its refused deposit took the set again (host 1, friend 0)
    [Fact]
    public void A_note_waits_while_this_games_own_action_on_the_quest_is_open() {
        Assert.Equal(QuestRewards.Payout.Wait, QuestRewards.OnNote(100, null, null, ownOpen: true));
        Assert.Equal(QuestRewards.Payout.Wait, QuestRewards.OnNote(110, 100, 100.3, ownOpen: true));
        Assert.Equal(QuestRewards.Payout.Pay, QuestRewards.OnNote(110, 100, 100.3, ownOpen: false));
    }

    [Fact]
    public void A_note_for_a_quest_this_game_did_not_hand_in_lately_is_paid() {
        Assert.Equal(QuestRewards.Payout.Pay, QuestRewards.OnNote(100, null, null));
        Assert.Equal(QuestRewards.Payout.Pay, QuestRewards.OnNote(200, 100, null));
    }
}
