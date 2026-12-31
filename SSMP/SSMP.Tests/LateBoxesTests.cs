using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class LateBoxesTests {
    // Cog_08's Song Automaton Shield, facing the host as the friend comes in: its guard's box on in the host's game only
    [Fact]
    public void A_copys_first_state_brings_its_box_switches() => Assert.True(LateBoxes.Takes(false, false));

    // a later state's switches are replayed as they happen
    [Fact]
    public void A_later_state_does_not() => Assert.False(LateBoxes.Takes(true, false));

    // an enemy's own body: ColliderComponent keeps it
    [Fact]
    public void An_entitys_own_body_is_left_alone() => Assert.False(LateBoxes.Takes(false, true));
}
