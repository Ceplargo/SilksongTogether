using SSMP.Game.Client.Entity.Action;
using Xunit;

// (0.7.1 World, NOTES 3044) Coral_27's Roar Drillers' sound gate: the scene host sends an event on only when its own
// gate took it, so the other games play the sound as many times as the host's did
public class RoomGatesTests {
    [Theory]
    [InlineData("Roar Drillers", "Audio Control", true)]
    [InlineData("Roar Drillers", "Control", false)]
    [InlineData("Coral Conch Driller Roar", "Audio Control", false)]
    [InlineData(null, "Audio Control", false)]
    public void Only_the_roar_drillers_sound_fsm_is_a_gate(string? target, string? fsm, bool gated) =>
        Assert.Equal(gated, RoomGates.Gated(target, fsm));

    [Theory]
    [InlineData("Impact", 0.05f, false, true)] // in its wait from an earlier event: dropped (the host's 3 ms case)
    [InlineData("Emerge", 0.197f, false, true)]
    [InlineData("Impact", 0f, false, false)] // just entered by this event: taken
    [InlineData("Impact", 0f, true, true)] // a second event in the frame it took one: dropped
    [InlineData("Idle", 0f, false, false)]
    public void An_event_is_dropped_only_while_the_gate_waits_from_before(string state, float waited, bool took,
        bool dropped) => Assert.Equal(dropped, RoomGates.Dropped(state, waited, took));
}
