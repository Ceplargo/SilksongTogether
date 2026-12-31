using SSMP.Game.Client.Save.Complex;
using SSMP.Game.Server.Save;
using Xunit;

namespace SSMP.Tests;

public class ActionClaimsTests {
    private const string Sherma = "quest:Save Sherma";

    private static byte[] Quests(string quest, int completed) => ProjectionOps.Encode(true,
        [new EntryChange(quest, "IsAccepted", 1), new EntryChange(quest, "IsCompleted", completed)]);

    // (0.7.4) Sherma still stood at "Can Talk" in the friend's game: 65 s after the host's end she gave a second spool piece
    [Fact]
    public void A_done_quest_stays_its_first_finishers() {
        var claims = new ActionClaims();
        Assert.True(claims.Claim(Sherma, "host", 0, Quests("Save Sherma", 0)));
        Assert.False(claims.Claim(Sherma, "friend", 65, Quests("Save Sherma", 1)));
        Assert.False(claims.Claim(Sherma, "friend", 7200, Quests("Save Sherma", 1)));
        Assert.True(claims.Claim(Sherma, "host", 7300, Quests("Save Sherma", 1))); // the finisher's own later end, or its rejoin
    }

    [Fact]
    public void A_quest_taken_again_is_the_next_finishers() {
        const string courier = "quest:Courier Delivery Bonebottom";
        var claims = new ActionClaims();
        Assert.True(claims.Claim(courier, "host", 0, Quests("Courier Delivery Bonebottom", 0)));
        Assert.True(claims.Claim(courier, "friend", 65, Quests("Courier Delivery Bonebottom", 0))); // its reward first
        Assert.True(claims.Claim(courier, "friend", 66, Quests("Courier Delivery Bonebottom", 1)));
        Assert.False(claims.Claim(courier, "host", 200, Quests("Courier Delivery Bonebottom", 1)));
    }

    [Fact]
    public void Another_quests_end_or_no_stored_quests_keep_no_marker() {
        var claims = new ActionClaims();
        claims.Claim(Sherma, "host", 0, null);
        Assert.True(claims.Claim(Sherma, "friend", 65, Quests("Save City Merchant", 1)));
        Assert.True(claims.Claim(Sherma, "host", 130, null));
        claims.Claim("shop:Save Sherma", "host", 0, null);
        Assert.True(claims.Claim("shop:Save Sherma", "friend", 65, Quests("Save Sherma", 1)));
    }

    // (0.7.4) an enemy that two players had both hit counted twice in the journal
    [Fact]
    public void One_death_is_one_players_kill_and_the_next_death_is_anyones() {
        var claims = new ActionClaims();
        var (first, second) = (ActionClaims.Kill(7), ActionClaims.Kill(8)); // the same enemy, back in the same visit
        Assert.True(claims.Claim(first, "friend", 0));
        Assert.False(claims.Claim(first, "host", 0.1));
        Assert.False(claims.Claim(first, "third", 0.2));
        Assert.True(claims.Claim(second, "host", 0.3));
        Assert.True(claims.Claim(first, "friend", 0.4)); // sent again
        Assert.True(ActionClaims.GoesAlone(first));
    }

    // (0.7.4) two players who took Dust_06's Simple Key 2 ms apart had two
    [Fact]
    public void One_pickup_is_one_players_take() {
        var claims = new ActionClaims();
        var key = ActionClaims.Take("Dust_06", "CollectedDustCageKey", null, false, 1)!;
        Assert.True(claims.Claim(key, "host", 0));
        Assert.False(claims.Claim(key, "friend", 0.002));
        Assert.False(claims.Claim(key, "third", 0.1));
        Assert.True(ActionClaims.GoesAlone(key));
        Assert.True(ActionClaims.GoesAlone(ActionClaims.Kill(7)));
        Assert.False(ActionClaims.GoesAlone(Sherma)); // a wish's changes go back to the server's value
    }

    [Fact]
    public void Only_a_pickup_with_a_name_of_its_own_that_never_comes_back_is_claimed() {
        Assert.NotNull(ActionClaims.Take("Bone_04", null, "Shard A", false, 1));
        Assert.NotEqual(ActionClaims.Take("Bone_04", null, "Shard A", false, 1), ActionClaims.Take("Bone_05", null, "Shard A", false, 1));
        Assert.NotEqual(ActionClaims.Take("Bone_04", null, "Shard A", false, 1), ActionClaims.Take("Bone_04", null, "Shard B", false, 1));
        Assert.Null(ActionClaims.Take("Bone_04", null, "Shard A", true, 1)); // out again after a rest: its next take is anyone's
        Assert.Null(ActionClaims.Take("Bone_04", null, "Shard A", false, 2)); // two of that name: each is a take
        Assert.Null(ActionClaims.Take("Bone_04", "", null, false, 0)); // nothing saves it: out again at each visit
    }

    [Fact]
    public void A_second_claim_of_one_marker_is_refused() {
        var claims = new ActionClaims();
        Assert.True(claims.Claim("quest:Pilgrim Rags", "host", 0));
        Assert.False(claims.Claim("quest:Pilgrim Rags", "friend", 0.02));
    }

    [Fact]
    public void A_second_claim_by_the_same_player_is_not_refused() {
        var claims = new ActionClaims();
        Assert.True(claims.Claim("pb:Bone_East_20:Heart Piece", "friend", 0));
        // The same action's next update, one resent, and one held over a dropped connection and sent with a rejoin
        Assert.True(claims.Claim("pb:Bone_East_20:Heart Piece", "friend", 0.5));
        Assert.True(claims.Claim("pb:Bone_East_20:Heart Piece", "friend", 30));
    }

    [Fact]
    public void Claims_of_two_markers_both_pass() {
        var claims = new ActionClaims();
        Assert.True(claims.Claim("item:Magnetite Brooch", "host", 0));
        Assert.True(claims.Claim("item:Curveclaw", "friend", 0));
    }

    [Fact]
    public void Shared_values_and_money_are_put_back() {
        Assert.True(ActionClaims.PutsBack(true, "heartPieces"));
        Assert.True(ActionClaims.PutsBack(true, null)); // a world object's saved value
        Assert.True(ActionClaims.PutsBack(false, "geo"));
        Assert.True(ActionClaims.PutsBack(false, "ShellShards"));
    }

    [Fact]
    public void A_players_own_value_other_than_money_is_never_put_back() {
        // The game works maxHealth out from the shared maxHealthBase: putting the loser's old one back took the mask
        // the winner's shard gave everyone
        Assert.False(ActionClaims.PutsBack(false, "maxHealth"));
        Assert.False(ActionClaims.PutsBack(false, "playTime"));
    }

    [Fact]
    public void A_quest_end_that_cannot_end_opens_no_claim() {
        // An NPC's talk tries to end its quest to see whether it is ready (TryEndQuestV2's fail event): that must not
        // make the talker the quest's owner, or the other player's real hand-in a minute later would be refused
        Assert.False(ActionClaims.EndOpens(forceEnd: false, canComplete: false));
        Assert.True(ActionClaims.EndOpens(forceEnd: false, canComplete: true));
        Assert.True(ActionClaims.EndOpens(forceEnd: true, canComplete: false));
    }

    [Fact]
    public void An_actions_own_changes_carry_its_marker() {
        // what the action pays or gives, and the one value it sets
        Assert.True(ActionClaims.Owns("QuestCompletionData", "QuestCompletionData", false, null));
        Assert.True(ActionClaims.Owns("QuestCompletionData", "geo", false, null));
        Assert.True(ActionClaims.Owns("QuestCompletionData", "ShellShards", false, null));
        Assert.True(ActionClaims.Owns("QuestCompletionData", "Collectables", true, null));
        Assert.True(ActionClaims.Owns("Bone_East_20:Heart Piece", null, false, "Bone_East_20:Heart Piece"));
        Assert.True(ActionClaims.Owns("PurchasedBonebottomBrooch", "PurchasedBonebottomBrooch", false, null));
    }

    [Fact]
    public void Another_change_while_an_action_is_open_carries_no_marker() {
        // 0.3.14's gate: the host's game ended The Threadspun Town after the friend's, and these four, made while its
        // marker was open, were put back (hit_merge's defeatedMossMother among them, so Moss Mother's fight never started)
        foreach (var name in new[] { "spinnerDefeated", "encounteredSpinner", "bellShrineBellhart", "defeatedMossMother" }) {
            Assert.False(ActionClaims.Owns("QuestCompletionData", name, false, null));
        }

        Assert.False(ActionClaims.Owns("Bone_East_20:Heart Piece", null, false, "Bone_East_20:Breakable Wall"));
        Assert.False(ActionClaims.Owns(null, "defeatedMossMother", false, null)); // a shop item with no purchase flag
    }

    [Fact]
    public void A_marker_closes_when_its_room_is_left() {
        // held by a sequence, the host's hero kept its marker open across the tests' room changes (0.3.14's gate)
        Assert.True(ActionClaims.Closes(now: 3, opened: 0, busyUntil: 10, roomLeft: true, min: 2, max: 120));
        Assert.False(ActionClaims.Closes(now: 3, opened: 0, busyUntil: 10, roomLeft: false, min: 2, max: 120));
    }

    [Fact]
    public void A_marker_stays_open_its_shortest_time_and_while_the_hero_is_held() {
        Assert.False(ActionClaims.Closes(now: 1, opened: 0, busyUntil: 0, roomLeft: false, min: 2, max: 120));
        Assert.True(ActionClaims.Closes(now: 2.5, opened: 0, busyUntil: 0, roomLeft: false, min: 2, max: 120));
        Assert.True(ActionClaims.Closes(now: 121, opened: 0, busyUntil: 200, roomLeft: false, min: 2, max: 120));
    }

    [Fact]
    public void A_claim_ends_a_minute_after_its_players_last_update() {
        var claims = new ActionClaims();
        claims.Claim("quest:Pilgrim Rags", "host", 0);
        claims.Claim("quest:Pilgrim Rags", "host", 10);
        Assert.False(claims.Claim("quest:Pilgrim Rags", "friend", 69));
        Assert.True(claims.Claim("quest:Pilgrim Rags", "friend", 70));
    }
}
