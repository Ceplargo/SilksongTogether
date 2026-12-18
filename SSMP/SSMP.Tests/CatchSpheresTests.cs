using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class CatchSpheresTests {
    // the names the Roar and Wound States' spawns give their objects (probe_crypt_sphere, NOTES 468)
    [Fact]
    public void A_spawned_small_sphere_is_the_small_kind() =>
        Assert.Equal(1, CatchSpheres.Kind("Thread Sphere Slash(Clone)"));

    [Fact]
    public void The_lag_hit_s_large_sphere_is_the_large_kind() =>
        Assert.Equal(2, CatchSpheres.Kind("Thread Sphere Slash Large(Clone)"));

    // the twins' cases: the wound's other spawns are not spheres
    [Fact]
    public void A_void_strike_is_no_sphere() => Assert.Equal(0, CatchSpheres.Kind("black_health_hit(Clone)"));

    [Fact]
    public void No_object_is_no_sphere() => Assert.Equal(0, CatchSpheres.Kind(null));

    [Fact]
    public void A_sphere_s_kind_goes_through_its_effect_info() =>
        Assert.Equal(2, CatchSpheres.Read(CatchSpheres.Info(2, 5)));

    [Fact]
    public void A_wrong_effect_info_is_no_sphere() {
        Assert.Equal(0, CatchSpheres.Read(null));
        Assert.Equal(0, CatchSpheres.Read([7]));
        Assert.Equal(0, CatchSpheres.Read([1, 1]));
    }
}
