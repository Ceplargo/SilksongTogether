using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class DigSoundsTests {
    [Theory]
    [InlineData("Dig In", "Attack Recover Q")]
    [InlineData("Dig Out", "Dig In")]
    [InlineData("Dig Out", null)] // up from under the ground as the fight starts, no clip played yet
    public void A_thread_rakers_copy_plays_its_dig_as_the_clip_starts(string clip, string? before) =>
        Assert.True(DigSounds.Plays(EntityType.ThreadRaker, clip, before));

    [Theory]
    [InlineData("Dig In")]
    [InlineData("Dig Out")]
    public void A_clip_sent_again_plays_no_second_sound(string clip) =>
        Assert.False(DigSounds.Plays(EntityType.ThreadRaker, clip, clip));

    [Theory]
    [InlineData("Walk F")]
    [InlineData("Attack")]
    [InlineData(null)]
    public void Its_other_clips_are_silent_here(string? clip) =>
        Assert.False(DigSounds.Plays(EntityType.ThreadRaker, clip, "Dig In"));

    [Fact]
    public void Another_enemys_dig_is_left_alone() =>
        Assert.False(DigSounds.Plays(EntityType.SkullBrute, "Dig In", "Walk F"));
}
