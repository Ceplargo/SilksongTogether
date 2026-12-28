using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.5 enemies B, PEAK) The game's AmbientSway sets a Crystal Drifter's place from where it started: left on its copy,
// it put the copy 1 to 3 units off the scene host's drifter at its profile's rate
public class CopyMoversTests {
    [Fact]
    public void A_copys_ambient_sway_is_turned_off() {
        Assert.True(CopyMovers.Placed("AmbientSway"));
    }

    // an airship's crew: the friend fell in the sea, came back 580 units off, and the Cannon fighting the host was gone
    [Fact]
    public void A_copys_offscreen_cleanup_is_turned_off() {
        Assert.True(CopyMovers.Placed("OffscreenCleanup"));
    }

    [Fact]
    public void Parts_that_place_nothing_stay_on() {
        Assert.False(CopyMovers.Placed("SpriteFlash"));
        Assert.False(CopyMovers.Placed("Recoil"));  // SSMP sets the copy's up itself
        Assert.False(CopyMovers.Placed("PredictiveInterpolation"));
    }
}
