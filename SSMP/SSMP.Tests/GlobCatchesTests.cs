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
    [InlineData("Bay Pirate Cannonball(Clone)", false)]
    public void Only_a_gulls_glob_catches(string name, bool catches) => Assert.Equal(catches, GlobCatches.Catches(name));
}
