using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7.1 sounds B (NOTES 3199): the Bell Eater's bomb stayed squashed on the copy after a bounce, its blast 1.25 times too wide
public class BombSizeTests {
    [Theory]
    [InlineData("Giant Centipede Bomb(Clone)", true)]
    [InlineData("Trobbio Bomb(Clone)", false)] // keeps the host's proportions already
    [InlineData("Shot Giant Centipede(Clone)", false)]
    public void Only_the_Bell_Eaters_bomb_takes_the_hosts_size(string name, bool takes) =>
        Assert.Equal(takes, BombBounces.TakesSize(name));
}
