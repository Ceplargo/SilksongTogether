using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.5 enemies B, PEAK E2) The Peaks Drifter's root has two boxes, and its Die turns both off: its copy keeps every root
// collider in step, or the second (the one that hurts heroes) stayed on in the friend's game while the drifter was away
public class RootCollidersTests {
    [Fact]
    public void Every_root_collider_is_kept_in_step() {
        Assert.Equal(2, RootColliders.Kept(2));  // the drifter's hurt box and its hero-hurting box
        Assert.Equal(1, RootColliders.Kept(1));
        Assert.Equal(0, RootColliders.Kept(0));
    }

    [Fact]
    public void A_change_of_any_of_them_is_sent_and_nothing_else_is() {
        Assert.True(RootColliders.Changed(null, new[] { true, true }));  // none sent yet
        Assert.True(RootColliders.Changed(new[] { false, true }, new[] { false, false }));  // the second alone
        Assert.True(RootColliders.Changed(new[] { true }, new[] { true, true }));
        Assert.False(RootColliders.Changed(new[] { false, false }, new[] { false, false }));
    }
}
