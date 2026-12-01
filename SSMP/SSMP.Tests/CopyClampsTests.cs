using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class CopyClampsTests {
    [Fact]
    public void A_root_copys_local_clamp_is_freed() =>
        // the Song Reed's copy at the scene's root: its clamp would read its world x 86.10 against a local limit of 5
        Assert.True(CopyClamps.Frees(isRootCopy: true, localSpace: true));

    [Fact]
    public void A_world_clamp_stays() => Assert.False(CopyClamps.Frees(isRootCopy: true, localSpace: false));

    [Fact]
    public void A_childs_local_clamp_stays() =>
        // a copy's child is still under its own parent, so its local place is the original's
        Assert.False(CopyClamps.Frees(isRootCopy: false, localSpace: true));
}
