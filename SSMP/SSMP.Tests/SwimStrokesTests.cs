using SSMP.Animation.Effects;
using Xunit;

namespace SSMP.Tests;

public class SwimStrokesTests {
    // the clips' names from HeroWaterController (build 27590378)
    [Theory]
    [InlineData("Surface IdleToSwim", "Stroke")]
    [InlineData("Surface TurnToSwim", "Stroke")]
    [InlineData("Spa Surface IdleToSwim", "Stroke")]
    [InlineData("Spa Surface TurnToSwim", "Stroke")]
    [InlineData("Swim Dash", "Sprint")]
    [InlineData("Swim Dash Turn", "Sprint")]
    [InlineData("Swim Dash Bonk", "None")]
    [InlineData("Surface Idle", "None")]
    [InlineData("Run", "None")]
    [InlineData(null, "None")]
    public void A_swimming_clip_names_its_loop(string? clip, string loop) =>
        Assert.Equal(loop, SwimStrokes.Of(clip).ToString());
}
