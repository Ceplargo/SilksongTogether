using System.Collections.Generic;
using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (0.6 mini PC opt-204) One HealthManager.Die hook for every copy, each call to the component that owns the manager
public class SharedDieTests {
    [Fact]
    public void Two_copies_in_one_room_each_get_their_own_die() {
        var byManager = new Dictionary<int, string> { [101] = "crawler", [102] = "crawler", [201] = "fly", [202] = "fly" };
        Assert.Equal("crawler", SharedDie.Owner(byManager, 101));
        Assert.Equal("crawler", SharedDie.Owner(byManager, 102));
        Assert.Equal("fly", SharedDie.Owner(byManager, 201));
        Assert.Equal("fly", SharedDie.Owner(byManager, 202));
    }

    [Fact]
    public void A_copy_left_behind_keeps_its_die_after_the_other_goes() {
        var byManager = new Dictionary<int, string> { [101] = "crawler", [102] = "crawler", [201] = "fly", [202] = "fly" };
        byManager.Remove(101);
        byManager.Remove(102);
        Assert.Null(SharedDie.Owner(byManager, 101));
        Assert.Equal("fly", SharedDie.Owner(byManager, 201));
        Assert.Equal("fly", SharedDie.Owner(byManager, 202));
        byManager[101] = "crawler again";
        Assert.Equal("crawler again", SharedDie.Owner(byManager, 101));
    }

    [Fact]
    public void A_die_on_an_enemy_with_no_copy_runs_the_games_own() {
        var byManager = new Dictionary<int, string> { [101] = "crawler" };
        Assert.Equal("crawler", SharedDie.Owner(byManager, 101));
        Assert.Null(SharedDie.Owner(byManager, 999));
    }

    [Fact]
    public void Die_is_hooked_once() => Assert.True(SharedDie.Shares());
}
