using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class OwnPausesTests {
    [Theory]
    [InlineData("Trapper Boss Spike")]
    [InlineData("Trapper Boss Spike (2)")]
    public void A_ground_spike_waits_in_idle_for_the_hosts_word(string name) {
        // (0.7 sounds B) its own random pause ended first: up to 0.17 s before the host's (2026-12-17_104820-sweep-pair2)
        Assert.Equal("Idle", OwnPauses.Waits("Trap Pause", name, "Control"));
    }

    [Fact]
    public void Its_rise_and_other_objects_are_left_alone() {
        foreach (var state in new[] { "Idle", "Antic Sfx", "Antic", "Attack Sfx", "Spikes Up", "Retract", null }) {
            Assert.Null(OwnPauses.Waits(state, "Trapper Boss Spike (1)", "Control"));
        }

        Assert.Null(OwnPauses.Waits("Trap Pause", "Trapper Barb Trap (1)", "Control"));
        Assert.Null(OwnPauses.Waits("Trap Pause", "Trapper Boss Spike", "Other"));
    }
}
