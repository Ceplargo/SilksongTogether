using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.3) A gull's glob that has caught this game's hero is followed no more, so it lets the hero go.</summary>
public class GlobCatchesTests {
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)] // in the air with nobody in it: the scene host's
    public void A_glob_that_holds_the_hero_is_its_own(bool caught, bool own) => Assert.Equal(own, GlobCatches.IsOwn(caught));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void And_goes_in_the_other_games(bool caught, bool goes) => Assert.Equal(goes, GlobCatches.GoesElsewhere(caught));

    [Theory]
    [InlineData(true, true)] // both players in one glob: the host's word of its end leaves it to let the hero go
    [InlineData(false, false)] // nobody in it: let go, and ended by the next word
    public void One_the_host_names_no_more_is_left_alone_while_it_holds_the_hero(bool caught, bool alone) =>
        Assert.Equal(alone, GlobCatches.EndsByItself(caught));

    [Theory]
    [InlineData("Bay Gull Glob(Clone)", true)]
    [InlineData("Slab Fly Glob(Clone)", true)]
    [InlineData("Bay Pirate Cannonball(Clone)", false)]
    public void Only_a_glob_catches(string name, bool catches) => Assert.Equal(catches, GlobCatches.Catches(name));

    [Theory]
    [InlineData(true, "Hit L", true)] // a gull's: its own bool, whatever the state
    [InlineData(false, "Hit L", false)]
    [InlineData(null, "Gooped Start", true)] // a Slab Fly's has none: from the catch till it has burst off the hero
    [InlineData(null, "Struggle Ready", true)]
    [InlineData(null, "Burst Out", true)]
    [InlineData(null, "Air", false)]
    [InlineData(null, "Burst", false)] // burst on the ground, empty
    [InlineData(null, "Cancel", false)] // a hero it could not catch
    [InlineData(null, null, false)]
    public void It_holds_the_hero_by_its_bool_or_its_state(bool? caught, string? state, bool holds) =>
        Assert.Equal(holds, GlobCatches.Holds(caught, state));

    [Theory]
    [InlineData("Slab Fly Glob(Clone)", "Cancel", true)] // it met a hero it can't catch (hurt just before), and is used up
    [InlineData("Slab Fly Glob(Clone)", "Land", false)]
    [InlineData("Slab Fly Glob(Clone)", "Burst", false)] // its own end
    [InlineData("Slab Fly Glob(Clone)", null, false)]
    [InlineData("Swamp Muckman Dart(Clone)", "Cancel", false)]
    public void One_that_met_a_hero_it_cannot_catch_is_used_up(string name, string? state, bool used) =>
        Assert.Equal(used, GlobCatches.Refused(name, state));

    [Theory]
    [InlineData("Slab Fly Glob(Clone)", "Air", "Cancel", true)] // a lag ahead or behind the copy: whichever it is in
    [InlineData("Slab Fly Glob(Clone)", "Land", "Cancel", true)]
    [InlineData("Slab Fly Glob(Clone)", "Struggle", "Cancel", false)] // it holds this game's own hero
    [InlineData("Slab Fly Glob(Clone)", "Burst", "Cancel", false)] // on its way out here too
    [InlineData("Slab Fly Glob(Clone)", "Recycle", "Cancel", false)]
    [InlineData("Slab Fly Glob(Clone)", "Cancel", "Cancel", false)]
    [InlineData("Slab Fly Glob(Clone)", "Air", "Land", false)] // any other break: ThrownBreaks.Applies alone
    [InlineData("Swamp Muckman Dart(Clone)", "Air", "Cancel", false)]
    public void And_the_scene_hosts_goes_with_it(string name, string now, string to, bool goes) =>
        Assert.Equal(goes, GlobCatches.TakesRefusal(name, now, to));

    [Theory]
    [InlineData("Slab Fly Glob(Clone)", 0f, true)]
    [InlineData("Slab Fly Glob(Clone)", 0.3f, false)]
    [InlineData("Slab Fly Glob(Clone)", float.NaN, false)]
    [InlineData("Swamp Muckman Dart(Clone)", 0f, false)]
    public void Globs_that_hit_a_hero_with_the_one_that_holds_it_are_used_up(string name, float since, bool used) =>
        Assert.Equal(used, GlobCatches.UsedUp(name, since));
}
