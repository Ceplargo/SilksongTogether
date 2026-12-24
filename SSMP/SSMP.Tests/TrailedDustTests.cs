using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

// (0.7.1 looks, NOTES 3053) names as Library_13's dump has them
public class TrailedDustTests {
    [Theory]
    [InlineData("Trobbio(Clone)")]
    [InlineData("Tormented Trobbio(Clone)")]
    public void A_Trobbios_copy_leaves_jump_dust_a_little_longer(string body) =>
        Assert.InRange(TrailedDust.Lasts("Pt JumpDust", body) ?? 0f, 0.35f, 0.36f);

    [Theory]
    [InlineData("Pt JumpDust", "Trobbio")] // the room's original
    [InlineData("Pt JumpDust", "Savage Beastfly(Clone)")] // another boss's dust of the same name
    [InlineData("Pt SlamFloor", "Trobbio(Clone)")]
    [InlineData("Pt SlamFloor", "Tormented Trobbio(Clone)")]
    public void Every_other_effect_is_the_games(string effect, string body) =>
        Assert.Null(TrailedDust.Lasts(effect, body));
}
