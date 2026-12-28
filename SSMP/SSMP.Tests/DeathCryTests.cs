using System.Linq;
using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.3) Both games pick a corpse's cry by its death's message (DeathCry).</summary>
public class DeathCryTests {
    [Fact]
    public void OneDeathGivesOnePick() =>
        Assert.Equal(DeathCry.Pick(166.3f, 5.4f, -12.5f, 21.7f, 1), DeathCry.Pick(166.3f, 5.4f, -12.5f, 21.7f, 1));

    [Fact]
    public void DeathsAndTheirCriesDiffer() {
        var deaths = Enumerable.Range(0, 50).SelectMany(i => new[] {
            DeathCry.Pick(166.3f + 0.01f * i, 5.4f, 0f, 0f, 0), DeathCry.Pick(166.3f + 0.01f * i, 5.4f, 0f, 0f, 1)
        });
        Assert.Equal(100, deaths.Distinct().Count());
        Assert.DoesNotContain(DeathCry.Pick(166.3f, 5.4f, 0f, 0f, DeathCry.Pieces), deaths);
    }
}
