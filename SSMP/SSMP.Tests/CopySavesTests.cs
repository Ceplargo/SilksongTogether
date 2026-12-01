using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.5 enemies B, Ward_09) A copy's own saved death kept the friend's copy of a live arena enemy dead and off
public class CopySavesTests {
    [Fact]
    public void A_copy_ignores_its_saved_death() {
        Assert.True(CopySaves.Ignored());
    }
}
