using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class InnerSoundsTests {
    [Theory]
    [InlineData("Messhall")]
    [InlineData("Messhall Enter")]
    public void The_mess_halls_scripts_have_their_sounds_sent(string state) => Assert.True(InnerSounds.Sends(state));

    [Theory]
    [InlineData("Dig Teleport")] // the Farmer Centipede's, which its copy plays with the clip (DigSounds)
    [InlineData("Jump In")]
    [InlineData(null)]
    public void Another_states_are_not(string? state) => Assert.False(InnerSounds.Sends(state));
}
