using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

public class CreatedFlingsTests {
    // NOTES 2747: the Bloom Puncher's Spawn Head creates Death Head and throws it
    [Fact]
    public void What_the_state_created_is_thrown_in_every_game() =>
        Assert.True(CreatedFlings.Sends("Death Head", ["Death Head"], []));

    // NOTES 2783: the Phantom's Death Explode takes Death Mask off her and throws it
    [Fact]
    public void What_the_state_took_off_its_parent_is_thrown_in_every_game() {
        Assert.True(CreatedFlings.Sends("Death Mask", [], ["Death Mask"]));
        Assert.False(CreatedFlings.Sends("Death Mask", [], ["Death Pin"]));
    }

    // the Bola Chucker's Projectile comes from the pool, which ThrownComponent follows
    [Fact]
    public void What_another_action_stored_is_not() => Assert.False(CreatedFlings.Sends("Projectile", [], []));

    // a Finger Blade's Stagger Bounce throws its own body
    [Fact]
    public void An_enemys_own_body_is_not() => Assert.False(CreatedFlings.Sends(null, ["Death Head", null], [null]));
}
