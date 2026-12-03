using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.5.1 Enemies B, Task 8: the Coral King's Air Spear (Memory_Coral_Tower) copies "Coral King"'s x scale as it attacks.
// In the friend's game that is SSMP's hidden original, which stands where its copy is but never turns (the probe: -1 from
// start to end, while the host's king turned +1 and -1), so the friend's spear dove from the other side in 6 of 13 dives.
public class CopyFacingsTests {
    [Fact]
    public void Only_the_air_and_uppercut_spears_reads_of_the_coral_king_take_the_copys_facing() {
        Assert.True(CopyFacings.Takes("Air Spear", "Control", "Coral King"));
        // the Uppercut Spear's Dir picks its side by his x scale (SendEventByScale): the rows' UC Antic, 10.2 units apart
        Assert.True(CopyFacings.Takes("Uppercut Spear", "Control", "Coral King"));
        Assert.False(CopyFacings.Takes("Cross Spears", "Control", "Coral King"));  // they take his place only
        Assert.False(CopyFacings.Takes("Air Spear", "Interrupt Control", "Coral King"));
        Assert.False(CopyFacings.Takes("Roar Spikes", "Control", "Coral King"));
        Assert.False(CopyFacings.Takes("Air Spear", "Control", "Coral King(Clone)"));
        Assert.False(CopyFacings.Takes("Air Spear", "Control", "Lace Boss2 New"));
    }

    [Fact]
    public void The_hidden_one_turns_only_when_its_facing_is_not_its_copys_and_keeps_its_size() {
        Assert.Equal(1.1f, CopyFacings.LocalX(-1.1f, -1.1f, 1.1f));    // copy turned right: the hidden one turns
        Assert.Equal(-1f, CopyFacings.LocalX(1f, 1f, -1f));
        Assert.Equal(-1f, CopyFacings.LocalX(-1f, -1f, -1f));          // already alike: as it was
        Assert.Equal(1f, CopyFacings.LocalX(1f, -1f, -1f));            // a turned parent: its world facing counts
        Assert.Equal(-1f, CopyFacings.LocalX(1f, -1f, 1f));
        Assert.Equal(-1f, CopyFacings.LocalX(-1f, -1f, 0f));           // a copy with no facing: as it was
    }
}
