using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

// (0.7 sounds B, NOTES 2153) the original's children take the copy's active states at the takeover (TC1's 10 stale)
public class TakeoverChildrenTests {
    // Moss Mother (Tut_03) taken over after her cocoon broke: the lead's and the copy's Terrain Block on, Cocoon off
    [Fact]
    public void Each_child_takes_its_copy_pairs_state() => Assert.Equal(
        new bool?[] { false, true, null },
        TakeoverStates.ChildrenFromCopy(new[] { "Cocoon", "Terrain Block", "Hit" }, new[] { true, false, true },
            new[] { "Terrain Block", "Hit", "Cocoon" }, new[] { true, true, false }));

    // a child the copy lacks keeps its own state; a child only on the copy (SSMP's own) is not looked at
    [Fact]
    public void A_child_without_a_pair_is_left_alone() => Assert.Equal(
        new bool?[] { null, true },
        TakeoverStates.ChildrenFromCopy(new[] { "Pin Projectile", "Cocoon/Splat Effect" }, new[] { true, false },
            new[] { "Cocoon/Splat Effect", "Copy Only" }, new[] { true, false }));

    // two children of one path pair in order, as hurt boxes do
    [Fact]
    public void Same_named_children_pair_in_order() => Assert.Equal(
        new bool?[] { true, null },
        TakeoverStates.ChildrenFromCopy(new[] { "Spike", "Spike" }, new[] { false, false },
            new[] { "Spike", "Spike" }, new[] { true, false }));

    // all alike: nothing set
    [Fact]
    public void Alike_children_are_not_set() => Assert.Equal(
        new bool?[] { null, null },
        TakeoverStates.ChildrenFromCopy(new[] { "A", "B" }, new[] { true, false }, new[] { "A", "B" }, new[] { true, false }));

    // (the project on Hits' hold) a switch-on waiting for its replay: the copy's box off, the scene host's on
    [Fact]
    public void A_box_waiting_for_its_replay_counts_as_on() => Assert.True(TakeoverStates.CopyShows(false, true));

    // ShortBox's held off: the copy's box still on for its physics step, the scene host's off
    [Fact]
    public void A_short_box_held_on_counts_as_off() => Assert.False(TakeoverStates.CopyShows(true, false));

    // no hold: as shown
    [Fact]
    public void An_unheld_child_counts_as_shown() {
        Assert.True(TakeoverStates.CopyShows(true, null));
        Assert.False(TakeoverStates.CopyShows(false, null));
    }

    // with the held box counted on, ChildrenFromCopy sets the original's box on (Bone Hunter Throw's Slash1 in Antic)
    [Fact]
    public void A_held_box_reaches_the_original() => Assert.Equal(
        new bool?[] { true },
        TakeoverStates.ChildrenFromCopy(new[] { "Slash1" }, new[] { false }, new[] { "Slash1" },
            new[] { TakeoverStates.CopyShows(false, true) }));
}
