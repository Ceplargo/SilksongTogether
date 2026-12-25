using SSMP.Animation.Effects;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.2) A copied slash's hit box goes on and off at the events the game's own does.</summary>
public class SlashBoxTests {
    [Theory]
    [InlineData("", true)]
    [InlineData(null, true)]
    [InlineData("Bounce", false)]
    public void Every_event_of_its_clip_counts_but_a_bounce(string? eventInfo, bool counts) =>
        Assert.Equal(counts, SlashBox.Counts(eventInfo));
}
