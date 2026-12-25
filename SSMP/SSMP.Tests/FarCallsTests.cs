using SSMP.Game.Client.Entity;
using Xunit;

// 0.7.1 Looks: Shadow_03's calls in the distance were heard in the scene host's game only
public class FarCallsTests {
    [Theory]
    [InlineData("Swamp Muckman Caller Audio", true)]
    [InlineData("Swamp Muckman Caller Audio (1)", true)]
    [InlineData("Swamp Muckman (1)", false)]
    [InlineData("Swamp Muckman FG", false)] // the ones that hop past in front stay followed
    public void Only_the_far_calls_object_is_left_out(string name, bool caller) =>
        Assert.Equal(caller, FarCalls.IsCaller(name));
}
