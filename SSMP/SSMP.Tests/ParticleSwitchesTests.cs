using SSMP.Game.Client.Entity.Action;
using Xunit;

// (0.7.3, NOTES 3794) PlayParticleEmitterConditional: the Huge Gull's nest dust, a Fisher's drips, the captain's sparks
public class ParticleSwitchesTests {
    [Theory]
    [InlineData(false, true, null, true)]   // it starts
    [InlineData(false, true, true, true)]   // it ran out and starts again
    [InlineData(false, true, false, true)]  // on, off, on
    [InlineData(true, false, true, false)]  // it stops
    [InlineData(true, false, null, false)]  // one still on from the state before stops
    public void A_switch_is_told(bool wasPlaying, bool wanted, bool? told, bool sent) =>
        Assert.Equal(sent, ParticleSwitches.Told(wasPlaying, wanted, told));

    [Theory]
    [InlineData(true, true, true)]     // it goes on
    [InlineData(false, false, null)]   // it stays off
    [InlineData(true, false, false)]   // stopped, its last particles still live: told once, not every frame
    public void Nothing_else_is(bool wasPlaying, bool wanted, bool? told) =>
        Assert.Null(ParticleSwitches.Told(wasPlaying, wanted, told));
}
