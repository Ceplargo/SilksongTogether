using SSMP.Game.Client.Entity.Action;
using Xunit;

public class EmissionResetsTests {
    // (0.7 looks, Task 7) the Savage Beastfly's Charge: Pt Charge on with resetOnExit goes off as the state ends
    [Fact]
    public void An_emission_turned_on_for_its_state_goes_off_on_exit() =>
        Assert.Equal(false, EmissionResets.OnExit(true, true));

    // one turned off for its state comes back on
    [Fact]
    public void An_emission_turned_off_for_its_state_comes_back_on_exit() =>
        Assert.Equal(true, EmissionResets.OnExit(true, false));

    // without resetOnExit the emission stays as set
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Without_reset_on_exit_nothing_changes(bool emission) =>
        Assert.Null(EmissionResets.OnExit(false, emission));
}
