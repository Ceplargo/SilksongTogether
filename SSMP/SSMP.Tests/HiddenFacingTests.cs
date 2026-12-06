using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class HiddenFacingTests {
    // NOTES 972: the friend's hidden Coral King faced -1 from start to end while his copy turned
    [Fact]
    public void A_hidden_original_facing_away_from_its_copy_turns() =>
        Assert.Equal(1.2f, HiddenFacing.TurnedX(1.2f, -1.2f, -1.2f));

    [Fact]
    public void One_facing_as_its_copy_stays() => Assert.Equal(-1.2f, HiddenFacing.TurnedX(-1.5f, -1.2f, -1.2f));

    // a parent turned to the left: the original's local x is positive while it faces left in the world
    [Fact]
    public void Under_a_turned_parent_the_local_sign_turns_against_the_world() =>
        Assert.Equal(-1f, HiddenFacing.TurnedX(1f, -1f, 1f));

    [Fact]
    public void Its_size_stays_its_own() => Assert.Equal(-0.8f, HiddenFacing.TurnedX(-2f, 0.8f, 0.8f));

    [Fact]
    public void A_flat_scale_is_left() => Assert.Equal(1f, HiddenFacing.TurnedX(0f, 1f, 1f));
}
