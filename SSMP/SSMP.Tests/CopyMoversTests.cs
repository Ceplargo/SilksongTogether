using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.5 enemies B, PEAK) The game's AmbientSway sets a Crystal Drifter's place from where it started: left on its copy,
// it put the copy 1 to 3 units off the scene host's drifter at its profile's rate
public class CopyMoversTests {
    [Fact]
    public void A_copys_ambient_sway_is_turned_off() {
        Assert.True(CopyMovers.Placed("AmbientSway"));
    }

    [Fact]
    public void Parts_that_place_nothing_stay_on() {
        Assert.False(CopyMovers.Placed("SpriteFlash"));
        Assert.False(CopyMovers.Placed("Recoil"));  // SSMP sets the copy's up itself
        Assert.False(CopyMovers.Placed("PredictiveInterpolation"));
    }
}
