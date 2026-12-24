using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B (NOTES 1577): a fresh copy given a later state never ran GetOwner, so its Self stayed empty and the
// Widow's bell's impact (AudioPlayRandom on Self) played nowhere
public class OwnerSlotTests {
    [Fact]
    public void An_empty_self_is_filled() => Assert.True(OwnerSlot.Fills("Self", true));

    [Fact]
    public void A_set_self_and_other_variables_are_left_alone() {
        Assert.False(OwnerSlot.Fills("Self", false));
        Assert.False(OwnerSlot.Fills("Hero", true));
        Assert.False(OwnerSlot.Fills("Target", true));
        Assert.False(OwnerSlot.Fills("", true));
    }
}
