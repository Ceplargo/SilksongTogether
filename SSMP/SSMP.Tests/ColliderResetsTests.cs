using SSMP.Game.Client.Entity.Action;
using Xunit;

public class ColliderResetsTests {
    // (0.7 looks) Sister Splinter's Slam Pos: her roof shaker, on for the state, goes off as it ends
    [Fact]
    public void A_collider_turned_on_for_its_state_goes_off_on_exit() =>
        Assert.Equal(false, ColliderResets.OnExit(true, true, false));

    // the Roachkeeper's Roll Air: one turned off for its state comes back on
    [Fact]
    public void A_collider_turned_off_for_its_state_comes_back_on_exit() =>
        Assert.Equal(true, ColliderResets.OnExit(true, false, false));

    // Seth's slashes, out for 0.02 s: on and off in one frame, it stays until a physics step has run with it
    [Theory]
    [InlineData(5.0f, 5.0f, true)]
    [InlineData(5.0f, 5.02f, false)]
    public void Its_off_waits_for_one_physics_step(float onAt, float fixedNow, bool waits) =>
        Assert.Equal(waits, ColliderResets.Waits(false, onAt, fixedNow));

    // one coming back on (the Roachkeeper's spikes) has nothing to wait for
    [Fact]
    public void Its_on_waits_for_nothing() => Assert.False(ColliderResets.Waits(true, 5.0f, 5.0f));

    // without resetOnExit it stays as set
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Without_reset_on_exit_nothing_changes(bool active) =>
        Assert.Null(ColliderResets.OnExit(false, active, false));

    // an entity's own collider is left to ColliderComponent: a reset after its newer state would undo it
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_entitys_own_collider_is_left_alone(bool active) =>
        Assert.Null(ColliderResets.OnExit(true, active, true));
}
