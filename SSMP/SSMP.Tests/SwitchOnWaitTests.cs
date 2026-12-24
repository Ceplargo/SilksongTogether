using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class SwitchOnWaitTests {
    // the Blade Spider's Blades (run 150001, the held attack): the host's damager update says on before the replayed
    // Attack actions arrive; the copy's Blades wait for the replay, which brings them at 0.75 of their size
    [Fact]
    public void A_switch_on_a_replay_carries_waits_for_the_replay() {
        Assert.Equal(SwitchOnWait.Act.Wait, SwitchOnWait.Decide(on: true, copyOn: false, replayCarries: true, waited: 0f));
        // past the blade_size held fixture's 0.1 s
        Assert.Equal(SwitchOnWait.Act.Wait, SwitchOnWait.Decide(on: true, copyOn: false, replayCarries: true, waited: 0.14f));
    }

    // no replay came in the window while the host's damager still says on: an on no replay carries, applied as before
    [Fact]
    public void It_falls_back_to_the_switch_on_after_the_window() {
        // (the project, question b) a replay whose first datagram was lost lands about 0.26 s on: the box is shown
        // before it, at the size it has, not hidden a quarter second
        Assert.Equal(SwitchOnWait.Act.Fallback, SwitchOnWait.Decide(on: true, copyOn: false, replayCarries: true, waited: 0.15f));
        Assert.Equal(SwitchOnWait.Act.Fallback, SwitchOnWait.Decide(on: true, copyOn: false, replayCarries: true, waited: 0.27f));
    }

    // the fault line: no replay came by the window, though the box was shown at 0.15 s
    [Fact]
    public void A_replay_is_lost_only_past_the_window() {
        Assert.False(SwitchOnWait.Lost(0.49f));
        Assert.True(SwitchOnWait.Lost(0.5f));
    }

    // a replay that switched an object on, taken once by the box that waits for it
    [Fact]
    public void An_arrival_is_taken_once() {
        SwitchOnWait.Watch(true);
        SwitchOnWait.NoteArrival(7);
        Assert.True(SwitchOnWait.TakeArrival(7));
        Assert.False(SwitchOnWait.TakeArrival(7));
        Assert.False(SwitchOnWait.TakeArrival(8));
        SwitchOnWait.Watch(false);
    }

    // (the project) every replayed switch-on notes its object: with no box watching, nothing is kept
    [Fact]
    public void An_arrival_with_nothing_pending_is_not_kept() {
        SwitchOnWait.NoteArrival(11);
        Assert.Equal(0, SwitchOnWait.ArrivalsHeld);
        Assert.False(SwitchOnWait.TakeArrival(11));
    }

    // the last box to stop watching empties the set, an arrival no box took included
    [Fact]
    public void The_set_empties_when_no_box_watches() {
        SwitchOnWait.Watch(true);
        SwitchOnWait.NoteArrival(12);
        SwitchOnWait.Watch(false);
        Assert.Equal(0, SwitchOnWait.ArrivalsHeld);
    }

    // an off, a copy already on, or an object no replayed ActivateGameObject switches on: as today
    [Fact]
    public void Anything_else_applies_at_once() {
        Assert.Equal(SwitchOnWait.Act.Apply, SwitchOnWait.Decide(on: false, copyOn: false, replayCarries: true, waited: 0f));
        Assert.Equal(SwitchOnWait.Act.Apply, SwitchOnWait.Decide(on: true, copyOn: true, replayCarries: true, waited: 0f));
        Assert.Equal(SwitchOnWait.Act.Apply, SwitchOnWait.Decide(on: true, copyOn: false, replayCarries: false, waited: 0f));
    }
}
