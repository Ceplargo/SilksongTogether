using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

[Collection("LeaveWindow")]
public class LeaveWindowTests {
    public LeaveWindowTests() => LeaveWindow.End(0f);

    // in the room: an enemy's "inactive" goes out as always
    [Fact]
    public void Inactive_goes_out_while_not_leaving() {
        Assert.False(LeaveWindow.Leaving);
        Assert.True(LeaveWindow.SendsInactive());
    }

    // Arborium_04: the leaving host's pool switched off the respawner's enemies; that "inactive" stays home
    [Fact]
    public void Inactive_stays_home_from_the_unload_until_the_scene_change() {
        LeaveWindow.Begin(10f);
        Assert.True(LeaveWindow.Leaving);
        Assert.False(LeaveWindow.SendsInactive());
        Assert.Equal(1.5f, LeaveWindow.End(11.5f));
        Assert.True(LeaveWindow.SendsInactive());
    }

    // UnloadingLevel can come twice in one leave: the window is timed from the first
    [Fact]
    public void A_second_begin_keeps_the_first_time() {
        LeaveWindow.Begin(10f);
        LeaveWindow.Begin(10.8f);
        Assert.Equal(2f, LeaveWindow.End(12f));
    }

    // (0.7, the game's update) as the new game leaves Arborium_04 its crawlers' colliders go off (by what, not yet
    // known; the old game kept them on): the leaving host sent Arborium_04's crawlers "collider off", and the
    // friend took one over with no collider and gravity 1, so it fell through the floor (takeover_pooled, 2 of 2)
    [Fact]
    public void Collider_changes_stay_home_from_the_unload_until_the_scene_change() {
        Assert.True(LeaveWindow.SendsColliders());
        LeaveWindow.Begin(10f);
        Assert.False(LeaveWindow.SendsColliders());
        LeaveWindow.End(10.4f);
        Assert.True(LeaveWindow.SendsColliders());
    }

    // a scene change with no leave before it (the first load): nothing to time
    [Fact]
    public void An_end_with_no_begin_times_nothing() {
        Assert.Null(LeaveWindow.End(5f));
    }
}
