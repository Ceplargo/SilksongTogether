using Xunit;
using static BossRule.CopyTalkRule;

namespace BossRule.Tests;

// (0.7.1 World, S27 and S29) only the game that runs Garmond, or the resting Song Knight, could talk to him (NOTES 2903, 966)
public class CopyTalkRuleTests {
    [Theory]
    [InlineData("Library_09", "Garmond Fighter")]
    [InlineData("Song_24", "Song Knight Resting NPC")]
    [InlineData("Song_07", "Song Knight Resting NPC")]
    [InlineData("Hang_02", "Song Knight Resting NPC")]
    [InlineData("Hang_17b", "Song Knight")]
    [InlineData("Bone_04", null)]
    [InlineData(null, null)]
    public void His_rooms(string room, string body) => Assert.Equal(body, In(room)?.Body);

    [Theory]
    [InlineData("Cit NPC", "Idle")]
    [InlineData("Cit WalkTo", "")]
    [InlineData("Setup 1", "")]
    public void Garmond_takes_a_talk_only_as_he_stands_for_one(string body, string waits) =>
        Assert.Equal(waits, Waits(Garmond, body));

    [Theory]
    [InlineData("Dormant", "")]
    [InlineData("Idle", "Idle")]
    [InlineData("Wake", "")]
    [InlineData("Bowing Idle", "Bowing Idle")]
    [InlineData("Sing", "Bowing Idle")]
    [InlineData("Leave Antic", "")]
    public void The_knight_takes_one_asleep_or_bowing(string body, string waits) => Assert.Equal(waits, Waits(Knight, body));

    [Theory]
    [InlineData("Sleeping", "Sleeping")]
    [InlineData("Bowing", "Bowing")]  // woken, and her player left the talk
    [InlineData("Hornet Call", "")]
    [InlineData("Enc Dormant", "")]  // met before: she wakes as a player comes near
    [InlineData("Idle", "")]  // her fight
    public void The_sentinel_takes_one_asleep_or_bowing(string body, string waits) => Assert.Equal(waits, Waits(Sentinel, body));

    [Theory]
    [InlineData("Chase Target", true, true)]
    [InlineData("Chase Target", false, false)]  // his fight beside the players, against the pilgrims
    [InlineData("Cit NPC", true, false)]  // called off: the flag stays
    [InlineData("Hornet Defeated", true, false)]
    public void His_spar_is_on_until_it_ends(string body, bool heroBattle, bool on) =>
        Assert.Equal(on, Sparring(Garmond, body, heroBattle));

    [Theory]
    [InlineData("Hornet Defeated", true, 3f, true)]
    [InlineData("Hornet Defeated", true, 1f, false)]  // his pose is seen first
    [InlineData("Hornet Defeated", false, 9f, false)]  // this player is the one he beat: its room loads again
    [InlineData("Chase Target", true, 9f, false)]
    public void He_goes_on_from_a_player_he_beat_in_the_game_of_one_still_up(string body, bool heroUp, float stood, bool goes) =>
        Assert.Equal(goes, Stuck(Garmond, body, heroUp, stood));

    [Fact]
    public void The_knight_stands_over_nobody() => Assert.False(Stuck(Knight, "Hornet Defeated", true, 9f));

    [Theory]
    [InlineData("Idle", "friend|2", true)]
    [InlineData("", "", false)]
    public void A_state_comes_back_as_it_went(string waits, string who, bool spar) =>
        Assert.Equal((State, waits, spar, who), Parse(Word(waits, who, spar)));

    [Theory]
    [InlineData("ask", "ask", "")]
    [InlineData("yes|friend|2", "yes", "friend|2")]
    [InlineData("state|Idle", "state", "")]
    public void A_players_word(string word, string kind, string who) => Assert.Equal((kind, "", false, who), Parse(word));

    [Theory]
    [InlineData("Idle", "", true)]
    [InlineData("Idle", "me", true)]
    [InlineData("Idle", "other", false)]
    [InlineData("", "", false)]
    public void A_copy_offers_its_talk_while_nobody_else_has_it(string waits, string who, bool offers) =>
        Assert.Equal(offers, Offers(waits, who, "me"));

    [Fact]
    public void One_player_talks_at_a_time() {
        var turn = new TalkTurn();
        Assert.False(turn.Take("friend", false));
        Assert.True(turn.Take("friend", true));
        Assert.True(turn.Take("friend", false));
        Assert.False(turn.Take("host", true));
        Assert.False(turn.Give("host"));
        Assert.Equal("friend", turn.Who);
        Assert.True(turn.Give("friend"));
        Assert.True(turn.Take("host", true));
    }

    [Fact]
    public void A_talk_begun_under_the_last_scene_host_ends_under_the_next() => Assert.True(new TalkTurn().Give("friend"));
}
