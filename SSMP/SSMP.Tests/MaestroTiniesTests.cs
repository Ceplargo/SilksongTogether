using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.3) A taken-over Maestro's own three Tinies (NOTES 3792).</summary>
public class MaestroTiniesTests {
    [Theory]
    [InlineData("Die", true)]
    [InlineData("Dead", true)]
    [InlineData("Death Fx", true)]
    [InlineData("Swoop In", true)]
    [InlineData("Set Pos", true)]
    [InlineData("Swoop In Pause", true)]
    [InlineData("Forum Constraints", true)]
    [InlineData("Idle Follow", false)]
    [InlineData("Ready", false)]
    [InlineData("Fire", false)]
    [InlineData("", false)]
    public void A_dead_one_waits_for_his_call(string state, bool dead) => Assert.Equal(dead, MaestroTinies.WaitsDead(state));

    [Fact]
    public void Each_maestro_gets_the_three_nearest() {
        (float, float)[] maestros = [(0, 0), (100, 0)];
        (float, float)[] tinies = [(99, 1), (1, 1), (2, 0), (103, 0), (0, 3), (101, 5)];
        Assert.Equal([1, 0, 0, 1, 0, 1], MaestroTinies.Deal(maestros, tinies));
    }

    [Fact]
    public void No_maestro_gets_a_fourth() {
        Assert.Equal([0, 0, 0, 1], MaestroTinies.Deal([(0, 0), (50, 0)], [(1, 0), (2, 0), (3, 0), (4, 0)]));
        Assert.Equal([0, 0, -1, 0], MaestroTinies.Deal([(0, 0)], [(1, 0), (2, 0), (9, 0), (4, 0)]));
        Assert.Equal([-1], MaestroTinies.Deal([], [(1, 0)]));
    }
}
