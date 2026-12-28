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

    [Fact]
    public void A_host_in_their_game_takes_no_join() => Assert.True(OwnSave.HostStays(true, true));

    [Fact]
    public void A_player_who_does_not_host_may_join() => Assert.False(OwnSave.HostStays(false, true));

    [Fact]
    public void At_the_menu_nobody_is_held_back() => Assert.False(OwnSave.HostStays(true, false));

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
