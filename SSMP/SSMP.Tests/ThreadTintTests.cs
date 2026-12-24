using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.1 looks) A Black Thread copy's attack tint: black through the attack, then back (row 63).</summary>
public class ThreadTintTests {
    [Fact]
    public void The_copy_stays_black_while_the_attack_lasts() {
        Assert.Equal(0f, ThreadTint.Back(0f, 1f, 0.3f));
        Assert.Equal(0f, ThreadTint.Back(0.99f, 1f, 0.3f));
    }

    [Fact]
    public void The_copy_fades_back_after_the_attack_by_the_fades_part() {
        Assert.Equal(0.5f, ThreadTint.Back(1.15f, 1f, 0.3f)!.Value, 3);
        Assert.Equal(0f, ThreadTint.Back(1f, 1f, 0.3f)!.Value, 3);
    }

    [Fact]
    public void The_tint_is_over_once_its_fade_ends() {
        Assert.Null(ThreadTint.Back(1.31f, 1f, 0.3f));
        Assert.Null(ThreadTint.Back(1f, 1f, 0f));  // no fade: over with the attack
    }
}
