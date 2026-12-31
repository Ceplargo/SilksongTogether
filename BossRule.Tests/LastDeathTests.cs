using BossRule;
using Xunit;

namespace BossRule.Tests;

/// <summary>
/// (0.7.4, Steel Soul with friends) When the game's own death, which ends a Steel Soul run, may run in one game. Too early
/// costs somebody their save, so each way it must not has its own test.
/// </summary>
public class LastDeathTests {
    [Fact]
    public void Runs_in_a_save_nobody_else_has_played() {
        Assert.True(LastDeath.GamesOwn(online: true, playedAlone: true, others: 0, onRecord: false));
        Assert.True(LastDeath.GamesOwn(online: false, playedAlone: false, others: 0, onRecord: false));
    }

    [Fact]
    public void Not_while_the_only_living_friend_is_offline() => Assert.False(LastDeath.GamesOwn(true, false, 0, true));

    [Fact]
    public void Not_with_a_friend_in_the_game_the_last_word_did_not_know_yet() => Assert.False(LastDeath.GamesOwn(true, true, 1, true));

    [Fact]
    public void Not_before_the_servers_first_word() => Assert.False(LastDeath.GamesOwn(true, playedAlone: false, 0, false));

    [Fact]
    public void Not_in_the_save_opened_without_hosting_once_others_have_played() =>
        Assert.False(LastDeath.GamesOwn(false, false, 0, onRecord: true));

    [Fact]
    public void After_the_answer_that_the_save_is_no_steel_soul_one() => Assert.True(LastDeath.Refused(true, 3, 4, false));

    [Fact]
    public void Not_by_a_word_from_before_the_question() => Assert.False(LastDeath.Refused(true, 3, 3, false));

    [Fact]
    public void Not_while_the_server_has_not_been_told() => Assert.False(LastDeath.Refused(false, 3, 4, false));

    [Fact]
    public void Not_by_a_steel_soul_answer_or_none() {
        Assert.False(LastDeath.Refused(true, 3, 4, true));
        Assert.False(LastDeath.Refused(true, 3, 4, null));
    }
}
