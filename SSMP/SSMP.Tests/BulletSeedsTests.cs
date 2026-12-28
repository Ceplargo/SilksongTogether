using System.Linq;
using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (0.7.3) names as Bay_Island_Basement's dump has them
public class BulletSeedsTests {
    private static int Of(string name, float x = 0, float y = 0, int drawn = 8) => BulletSeeds.Of(name, x, y, () => drawn);

    [Fact]
    public void Her_bodys_seed_is_drawn_and_never_0() {
        Assert.Equal(9, Of("Pt Damaging Orbs"));
        Assert.NotEqual(0, Of("Pt Damaging Orbs", drawn: 0));
    }

    [Fact]
    public void A_pustules_seed_is_its_places() {
        Assert.Equal(Of("Pt Projectiles", 40.301f, 12.7f), Of("Pt Projectiles", 40.299f, 12.7f, drawn: 5));
        Assert.NotEqual(Of("Pt Projectiles", 40.3f, 12.7f), Of("Pt Projectiles", 44.3f, 12.7f));
    }

    [Fact]
    public void Other_particles_keep_their_own() => Assert.Equal(0, Of("Pt Submerge"));

    [Fact]
    public void Each_system_has_its_own_seed() =>
        Assert.Equal(12, Enumerable.Range(0, 12).Select(n => BulletSeeds.Nth(9, n)).Distinct().Count());
}
