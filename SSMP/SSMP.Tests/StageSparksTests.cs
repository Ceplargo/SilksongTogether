using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (0.7.1 looks, NOTES 3052) names as Library_13's dump has them
public class StageSparksTests {
    [Theory]
    [InlineData("Pt Ambient", "Flare Glitter", true)]
    [InlineData("Pt Ambient", "Rock Roller", false)] // another enemy's of the same name
    [InlineData("Pt Ambient", null, false)]
    [InlineData("Flare Glitter 1", "Flare Glitter", false)]
    public void Only_the_fireworks_stages_sparks_are_carried(string name, string? parent, bool carried) =>
        Assert.Equal(carried, StageSparks.Carries(name, parent));

    [Theory]
    [InlineData("Flare Glitter", "PlayParticleEmitter", true)]
    [InlineData("Flare Glitter", "WaitRandom", false)] // its states run on, for a game that takes the room over
    [InlineData("Trapdoor Bursts", "PlayParticleEmitter", false)]
    public void The_stages_own_FSM_does_not_play_them(string picker, string action, bool held) =>
        Assert.Equal(held, StagePicks.Holds("Antic", action, picker));

    [Fact]
    public void They_start_once_as_the_hosts_word_turns() {
        Assert.True(StageSparks.Starts(false, true));
        Assert.False(StageSparks.Starts(true, true));
        Assert.False(StageSparks.Starts(true, false));
        Assert.False(StageSparks.Starts(false, false));
    }
}
