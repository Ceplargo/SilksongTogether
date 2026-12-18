using SSMP.Game.Client.Entity.Action;
using Xunit;

public class ParticleMovesTests {
    // (0.7 looks, C9) the Last Judge's stomp dust: a particle system the FSM slides is moved on the copy too
    [Fact]
    public void A_moved_particle_system_is_sent() => Assert.True(ParticleMoves.Sends(true, false));

    // not the entity's own body (followed from the scene host's game), nor an object without particles
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void Not_otherwise(bool movesParticles, bool movesItsBody) =>
        Assert.False(ParticleMoves.Sends(movesParticles, movesItsBody));
}
