using SSMP.Game.Client.Entity.Action;
using Xunit;

public class CopyOffTests {
    // (0.7.4) left_rumble: a copy taken over goes off and changes no state, whatever its FSM does on coming back
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_taken_over_copys_actions_end(bool restarts) => Assert.True(CopyOff.Ends(true, restarts, false));

    // the scene host's enemy off: its state is left only if its FSM starts over, else it goes on once it is back
    [Fact]
    public void A_hidden_copys_actions_end_only_if_its_states_start_over() {
        Assert.True(CopyOff.Ends(false, true, false));
        Assert.False(CopyOff.Ends(false, false, false));
    }

    // delayed spawns and one-shots run out, as the scene host's game may have made them all
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Delayed_spawns_run_out(bool takenOver) => Assert.False(CopyOff.Ends(takenOver, true, true));
}
