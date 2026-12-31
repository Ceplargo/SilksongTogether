using System.Collections.Generic;
using SSMP.Game.Client.Save;
using Xunit;
using Step = SSMP.Game.Client.Save.OwnSave.Step;

namespace SSMP.Tests;

public class OwnSaveTests {
    [Fact]
    public void A_game_of_the_players_own_is_saved_before_a_join() => Assert.True(OwnSave.Needed(true, 1, false));

    [Fact]
    public void A_join_from_the_menu_saves_nothing() => Assert.False(OwnSave.Needed(false, 1, false));

    [Fact]
    public void The_hosts_world_left_by_a_drop_is_never_saved() => Assert.False(OwnSave.Needed(true, 0, false));

    [Fact]
    public void Nothing_is_saved_from_inside_a_session() => Assert.False(OwnSave.Needed(true, 1, true));

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 0)]  // the ending's or the quit's way to the menu: the session is left already
    [InlineData(true, 1)]
    public void A_friends_game_saves_nothing_of_the_hosts(bool connected, int slot) =>
        Assert.True(OwnSave.Skips(hosting: false, connected, slot));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void A_players_own_game_saves(int slot) => Assert.False(OwnSave.Skips(hosting: false, connected: false, slot));

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(false, 0)]
    public void A_host_always_saves(bool connected, int slot) => Assert.False(OwnSave.Skips(hosting: true, connected, slot));

    [Fact]
    public void A_hosts_save_is_written_then_the_hosting_stops_then_the_join() {
        var save = new OwnSave(100);
        Assert.Equal(Step.Save, save.Next(100, false, true, false, hosting: true));
        Assert.Equal(Step.Wait, save.Next(100.5, false, true, false, hosting: true));
        save.Answered(true);
        Assert.Equal(Step.StopHosting, save.Next(101, false, true, false, hosting: true));
        Assert.Equal(Step.Join, save.Next(101, false, true, false, hosting: false));
    }

    [Fact]
    public void Another_save_still_being_written_keeps_the_hosting_on() {
        var save = Saving(100);
        save.Answered(true);
        Assert.Equal(Step.Wait, save.Next(101, false, true, false, writing: true, hosting: true));
        Assert.Equal(Step.StopHosting, save.Next(102, false, true, false, hosting: true));
    }

    [Fact]
    public void A_host_whose_save_failed_hosts_on_and_does_not_join() {
        var save = Saving(100);
        save.Answered(false);
        Assert.Equal(Step.Refuse, save.Next(100.5, false, true, false, hosting: true));
        Assert.Equal(Step.Refuse, Saving(100).Next(100 + OwnSave.SaveSeconds, false, true, false, hosting: true));
        Assert.Contains("You are still hosting", OwnSave.Refusal(hosting: true));
        Assert.DoesNotContain("hosting", OwnSave.Refusal(hosting: false));
    }

    [Fact]
    public void A_host_with_no_moment_to_save_hosts_on_and_does_not_join() {
        var save = new OwnSave(100);
        Assert.Equal(Step.Wait, save.Next(101, false, false, false, hosting: true));
        Assert.Equal(Step.Refuse, save.Next(100 + OwnSave.MomentSeconds, false, false, false, hosting: true));
    }

    [Fact]
    public void A_hosting_left_over_at_the_menu_ends_before_the_join() =>
        Assert.Equal(Step.StopHosting, new OwnSave(100).Next(100, true, false, false, hosting: true));

    [Fact]
    public void Of_two_invites_the_later_one_is_joined_after_one_save() {
        var joined = new List<string>();
        var waiting = new WaitingJoin();
        Assert.True(waiting.Ask(() => joined.Add("first")));
        Assert.False(waiting.Ask(() => joined.Add("second")));
        waiting.Take()!();
        Assert.Equal(["second"], joined);
        Assert.Null(waiting.Take());
        Assert.True(waiting.Ask(() => joined.Add("third")));
    }

    [Fact]
    public void Saves_at_once_when_the_game_allows_a_quit_and_joins_once_it_is_written() {
        var save = new OwnSave(100);
        Assert.Equal(Step.Save, save.Next(100, false, true, false));
        Assert.Equal(Step.Wait, save.Next(101, false, true, false));
        save.Answered(true);
        Assert.Equal(Step.Join, save.Next(101.5, false, true, false));
    }

    [Fact]
    public void Waits_for_a_moment_the_game_allows_then_saves() {
        var save = new OwnSave(100);
        Assert.Equal(Step.Wait, save.Next(100, false, false, false));
        Assert.Equal(Step.Wait, save.Next(100 + OwnSave.MomentSeconds - 1, false, false, false));
        Assert.Equal(Step.Save, save.Next(100 + OwnSave.MomentSeconds - 0.5, false, true, false));
    }

    [Fact]
    public void No_moment_in_time_no_join() =>
        Assert.Equal(Step.Refuse, new OwnSave(100).Next(100 + OwnSave.MomentSeconds, false, false, false));

    [Fact]
    public void A_failed_save_is_no_join() {
        var save = Saving(100);
        save.Answered(false);
        Assert.Equal(Step.Refuse, save.Next(100.5, false, true, false));
    }

    [Fact]
    public void The_games_own_failure_box_is_no_join_before_the_player_closes_it() =>
        Assert.Equal(Step.Refuse, Saving(100).Next(100.5, false, false, true));

    [Fact]
    public void A_save_that_never_ends_is_no_join() {
        var save = Saving(100);
        Assert.Equal(Step.Wait, save.Next(100 + OwnSave.SaveSeconds - 1, false, true, false));
        Assert.Equal(Step.Refuse, save.Next(100 + OwnSave.SaveSeconds, false, true, false));
    }

    [Fact]
    public void The_time_for_the_save_starts_with_the_save() {
        var save = new OwnSave(100);
        save.Next(100, false, false, false);
        Assert.Equal(Step.Save, save.Next(114, false, true, false));
        Assert.Equal(Step.Wait, save.Next(114 + OwnSave.SaveSeconds - 1, false, true, false));
    }

    [Fact]
    public void A_player_who_quits_to_the_menu_while_it_waits_joins_from_there_with_no_second_save() {
        var save = new OwnSave(100);
        save.Next(100, false, false, false);
        Assert.Equal(Step.Join, save.Next(105, true, false, false));
    }

    [Fact]
    public void Another_save_still_being_written_holds_the_join() {
        var save = Saving(100);
        save.Answered(true);
        Assert.Equal(Step.Wait, save.Next(101, false, true, false, writing: true));
        Assert.Equal(Step.Join, save.Next(102, false, true, false));
    }

    private static OwnSave Saving(double now) {
        var save = new OwnSave(now);
        Assert.Equal(Step.Save, save.Next(now, false, true, false));
        return save;
    }
}
