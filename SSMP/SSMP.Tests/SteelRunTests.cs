using System.Linq;
using SSMP.Game.Server.Save;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (0.7.4, Steel Soul with friends) When a run is over. An end too early costs somebody their save, so each way a run
/// must not end has its own test.
/// </summary>
public class SteelRunTests {
    private static readonly string[] Three = ["host", "ann", "bo"];

    [Fact]
    public void Ends_when_everyone_who_played_is_dead() {
        Assert.True(SteelRun.Over(true, Three, ["bo", "host", "ann"]));
        Assert.True(SteelRun.Over(true, ["host"], ["host"]));  // nobody ever joined: the game's own Steel Soul
    }

    [Fact]
    public void A_dead_host_does_not_end_it_while_a_friend_lives() => Assert.False(SteelRun.Over(true, Three, ["host", "ann"]));

    [Fact]
    public void Dead_friends_do_not_end_it_while_the_host_lives() => Assert.False(SteelRun.Over(true, Three, ["ann", "bo"]));

    [Fact]
    public void Nobody_dead_does_not_end_it() => Assert.False(SteelRun.Over(true, Three, []));

    [Fact]
    public void A_normal_save_never_ends() => Assert.False(SteelRun.Over(false, Three, Three));

    [Fact]
    public void A_save_nobody_is_on_record_in_does_not_end() => Assert.False(SteelRun.Over(true, [], ["host"]));

    [Fact]
    public void The_dead_of_no_record_here_do_not_count_for_one_who_lives() =>
        Assert.False(SteelRun.Over(true, ["host", "ann"], ["host", "stranger", "another"]));

    [Fact]
    public void One_who_joined_since_the_last_save_counts_as_soon_as_a_death_is_kept() {
        // a death writes the dead and the names at once; the friends' own things follow with the next save
        var played = SteelRun.Played(["host"], ["host", "ann"]);
        Assert.Equal(["ann", "host"], played.OrderBy(key => key));
        Assert.False(SteelRun.Over(true, played, ["host"]));
        Assert.Equal(["ann", "host"], SteelRun.Played(["host", "ann"], []).OrderBy(key => key));  // a save from before the names were kept
    }

    // the copy kept from before a run's end held everyone's death: put back, it ended the run again at once
    [Fact]
    public void The_kept_copy_lets_the_last_to_die_live() {
        Assert.Equal(["host", "ann"], SteelRun.BeforeTheLast(["host", "ann", "bob"]));
        Assert.False(SteelRun.Over(true, Three, SteelRun.BeforeTheLast(["host", "ann", "bob"])));
        Assert.Empty(SteelRun.BeforeTheLast(null));
    }

    [Fact]
    public void One_who_goes_silent_while_dying_lives() => Assert.False(SteelRun.QuitKills(true, true, byWord: false, false));

    [Fact]
    public void One_who_quits_standing_lives() => Assert.False(SteelRun.QuitKills(true, dying: false, true, false));

    [Fact]
    public void A_quit_while_dying_kills_only_in_steel_soul() {
        Assert.True(SteelRun.QuitKills(true, true, true, false));
        Assert.False(SteelRun.QuitKills(steel: false, true, true, false));
        Assert.False(SteelRun.QuitKills(true, true, true, dead: true));  // no second death
    }

    [Fact]
    public void Whoever_lives_is_named_and_one_of_no_known_name_is_still_told_of() {
        Assert.Equal(["Ann", "a friend"], SteelRun.Living(Three, ["host"], new() { ["ann"] = "Ann", ["host"] = "Me" }));
        Assert.Empty(SteelRun.Living(Three, Three, new()));
    }
}
