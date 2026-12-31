using Xunit;

namespace BossRule.Tests;

public class VinePodsTests {
    [Theory]
    [InlineData("Active", 0f, 1)]     // this game is behind: it sizzles now
    [InlineData("Sizzle", 0.42f, 2)]  // ahead: its sizzle starts again, so both burst together
    [InlineData("Sizzle", 0f, 0)]     // together already
    [InlineData("Dormant", 0f, 0)]    // broken, or not grown yet
    [InlineData("Spit Projectiles", 0f, 0)]
    [InlineData(null, 0f, 0)]
    public void The_rooms_sizzle_is_every_games(string? state, float ran, int does) =>
        Assert.Equal((VinePods.Does) does, VinePods.On(state, ran));

    [Theory]
    [InlineData("Vine Sets/Lifeblood Vines Parent (2)/Alt/Lifeblood Vines Set D/Pustules/Lifeblood Vine Pustule Large (1)",
        "Lifeblood Vines Parent (2)/Alt/Lifeblood Vines Set D/Pustules/Lifeblood Vine Pustule Large (1)")]  // in its folder
    [InlineData("Lifeblood Vines Parent/Regular/a/Lifeblood Vine Pustule Large", "Lifeblood Vines Parent/Regular/a/Lifeblood Vine Pustule Large")]
    [InlineData("Lifeblood Vine Pustule Large", null)]  // another room's, on no vine of hers
    public void A_pod_has_one_name_wherever_its_vine_hangs(string path, string? name) => Assert.Equal(name, VinePods.Name(path));
}
