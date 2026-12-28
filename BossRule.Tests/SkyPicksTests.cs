using Xunit;

namespace BossRule.Tests;

public class SkyPicksTests {
    [Theory]
    [InlineData("Bay_Island", "ground lightning blasts", true)]
    [InlineData("Bay_Island", "Far_BG_lightning (2)", true)]
    [InlineData("Bay_Island", "bolt_activator_mid", true)]
    [InlineData("Bay_Island_Lab", "bolt activator (1)", true)]
    [InlineData("Bay_Fort_01", "blue bolt activator", true)]
    [InlineData("Bay_02", "cannonballs", true)]
    [InlineData("Bay_Armada", "initial set", true)]
    [InlineData("Bay_Island_Basement", "boss death blast", false)]  // Bosses'
    [InlineData("Bay_Pirate_Intro", "lvl3", false)]                 // the ink on this player's own screen
    [InlineData("Arborium_07", "Far_BG_lightning (2)", false)]
    public void The_bays_sky_is_followed(string scene, string timer, bool follows) =>
        Assert.Equal(follows, SkyPicks.Follows(scene, timer));

    [Fact]
    public void A_draw_goes_there_and_back() {
        var word = SkyPicks.Word("islands/initial set", [3, 17]);
        Assert.Equal("islands/initial set|3,17", word);
        var (path, on) = SkyPicks.Parse(word)!.Value;
        Assert.Equal("islands/initial set", path);
        Assert.Equal([3, 17], on);
        Assert.Null(SkyPicks.Parse(SkyPicks.Ask));
        Assert.Null(SkyPicks.Parse("a|b"));
        Assert.Null(SkyPicks.Parse("a|-1"));
    }

    [Theory]
    [InlineData(true, 0f, 0f, true)]    // the scene host's game always draws
    [InlineData(true, 30f, 0f, true)]
    [InlineData(false, 0f, 99f, false)] // the whole sky: only the scene host's
    [InlineData(false, 30f, 1f, false)] // round a hero: another game's draw fell in reach a second ago
    [InlineData(false, 30f, 6.5f, true)]  // none for longer than a round (6 s): the scene host's hero is far off
    public void Who_draws(bool sceneHost, float radius, float sinceNear, bool draws) =>
        Assert.Equal(draws, SkyPicks.Draws(sceneHost, radius, sinceNear, 6f));
}
