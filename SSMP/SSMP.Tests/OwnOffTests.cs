using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B: the Fourth Chorus's lava rocks blew up twice in the friend's game (rocks probe 2, Bone_East_08): the
// follow switched each Explosion on again in the frame the rock's own FSM switched it off, before the host's off came
public class OwnOffTests {
    [Fact]
    public void A_part_its_own_fsm_switched_off_while_the_host_still_shows_it_is_its_own_off() {
        Assert.True(OwnOff.TurnedOff(true, false, true));
        Assert.False(OwnOff.TurnedOff(false, false, true)); // the follow never left it on: the host's new start
        Assert.False(OwnOff.TurnedOff(true, false, false)); // the host's word is off too
        Assert.False(OwnOff.TurnedOff(true, true, true)); // still on
    }

    [Fact]
    public void The_follow_leaves_it_off_until_the_hosts_word_turns_off() {
        Assert.True(OwnOff.Holds(10f, 10.05f, true));
        Assert.False(OwnOff.Holds(10f, 10.05f, false)); // the host's off has come
        Assert.False(OwnOff.Holds(10f, 10.3f, true)); // no off in MaxHold: it follows again
        Assert.False(OwnOff.Holds(float.NegativeInfinity, 10f, true)); // never switched off here
    }

    // 0.7.1 looks: a pop's blast off the host's camera keeps its box on there for 1 s; the copy's, long ended, was switched on
    // again every 0.26 s (2026-12-20_110655-sweep-pair2)
    [Fact]
    public void A_pop_that_ended_by_itself_stays_ended_until_the_hosts_word_turns_off() {
        Assert.True(OwnOff.Holds(10f, 10.3f, true, OwnOff.StaysEnded("Delayed Pop Explosion Trobbio(Clone)")));
        Assert.False(OwnOff.Holds(10f, 10.3f, false, true)); // the host's off has come
        Assert.False(OwnOff.Holds(float.NegativeInfinity, 10f, true, true)); // never ended here: its one start was lost
        Assert.False(OwnOff.StaysEnded("DF Lava Rock(Clone)")); // the other rows keep the cap they were run with
        Assert.False(OwnOff.StaysEnded("SG Lava Rock (12)"));
    }

    // 0.7.1 looks: the friend's rock blew first and its blast ended before the host's word came on; that late on switched
    // the ended box on again for a frame (2026-12-20_115525-sweep, Dock_09)
    [Fact]
    public void A_blast_of_its_own_that_ended_before_the_hosts_word_came_on_stays_off_when_it_comes() {
        Assert.True(OwnOff.EndedFirst(true, false, false, 10f));
        Assert.False(OwnOff.EndedFirst(true, false, false, float.NegativeInfinity)); // not its own start: the host's off
        Assert.False(OwnOff.EndedFirst(true, false, true, 10f)); // the host's word on: OwnOff's own off
        Assert.False(OwnOff.EndedFirst(true, true, false, 10f)); // still on
        Assert.True(OwnOff.HoldsEnded(10f, 10.05f, true));
        Assert.False(OwnOff.HoldsEnded(10f, 10.05f, false)); // the host's word is off: nothing to hold against
        Assert.False(OwnOff.HoldsEnded(10f, 10.3f, true)); // the host's on came after MaxHold: it follows again
        Assert.True(OwnOff.HoldsEnded(10f, 10.9f, true, true)); // a pop stays ended
        Assert.False(OwnOff.HoldsEnded(float.NegativeInfinity, 10f, true, true)); // never ended first here
    }

    // its mirror: the friend's rock blew first, the follow switched its Explosion off on the host's old word and on again
    // when the host's start came (ownoff probe, 2026-12-11_010339 and 010340)
    [Fact]
    public void A_part_its_own_fsm_switched_on_while_the_host_still_shows_it_off_is_its_own_start() {
        Assert.True(OwnOff.TurnedOn(false, true, false));
        Assert.False(OwnOff.TurnedOn(true, true, false)); // the follow left it on: not a new start of its own
        // (0.7.1 looks) the host's word on too: still its own start (probe_pop_blink: begun with the host's on, cut by its off)
        Assert.True(OwnOff.TurnedOn(false, true, true));
        Assert.False(OwnOff.TurnedOn(false, false, false)); // still off
    }

    // Hits (NOTES 2386): the holds reached every stage copy; the Skull Tyrant's boulder fired its own LAND in the air in
    // the friend's game and HoldsOn left its Impact Damager on there ahead of the host's word (runs 081807, 082756)
    [Fact]
    public void Only_the_named_rows_are_held() {
        Assert.True(OwnOff.Named("SG Lava Rock"));
        Assert.True(OwnOff.Named("SG Lava Rock (12)"));
        Assert.True(OwnOff.Named("DF Lava Rock")); // (0.7 hits) the Dock Foremen's, thrown and the barrels'
        Assert.True(OwnOff.Named("DF Lava Rock(Clone)"));
        Assert.True(OwnOff.Named("Delayed Pop Explosion Trobbio(Clone)")); // (0.7.1 looks) his tornado's pops
        Assert.False(OwnOff.Named("Bone_Boulder SK (9)")); // the Skull Tyrant's boulder
        Assert.False(OwnOff.Named("Spinner AtkBell")); // the Widow's bell, a stage copy nobody ran with the holds
        Assert.False(OwnOff.Named(""));
    }

    [Fact]
    public void The_follow_leaves_it_on_until_the_hosts_word_turns_on() {
        Assert.True(OwnOff.HoldsOn(10f, 10.05f, false));
        Assert.False(OwnOff.HoldsOn(10f, 10.05f, true)); // the host's start has come
        Assert.False(OwnOff.HoldsOn(10f, 10.3f, false)); // no start in MaxHold: it follows again
        Assert.False(OwnOff.HoldsOn(float.NegativeInfinity, 10f, false)); // never switched on here
    }

    [Fact]
    public void A_part_already_on_under_its_own_start_shares_it() {
        // (0.7.1 looks, probe_pop_blink) the pop's Hero Damager, left on under its Explosion while that was off, as the
        // Explosion comes on by its own FSM: its own start too, so the host's off word does not switch it off for a frame
        Assert.True(OwnOff.SharesStart(true, true));
        Assert.False(OwnOff.SharesStart(true, false)); // off under it: its own start, if any, comes by itself
        Assert.False(OwnOff.SharesStart(false, true)); // not under the part that started
    }

    [Fact]
    public void The_hosts_on_word_keeps_the_copys_own_start() {
        // (0.7.1 looks, probe_pop_blink) the host's late on, a frame before its off, cleared the pop's own start, and the
        // off then switched off the blast its own FSM still ran: a one-frame blink
        Assert.False(OwnOff.ForgetsStart(true, 10f, 10.05f));
        Assert.False(OwnOff.ForgetsStart(false, 10f, 10.05f));
        // a stale own start, from a blast more than MaxHold before the host's next on, is cleared by that on: the new blast
        // follows its host's timing (EndedFirst, uncapped, would read the stale start and hold it off)
        Assert.True(OwnOff.ForgetsStart(true, 10f, 10.3f));
        Assert.False(OwnOff.ForgetsStart(false, 10f, 10.3f)); // its word off: HoldsOn's cap ends that hold anyway
    }

    [Fact]
    public void No_pop_blast_is_dropped_outside_its_twin() {
        Assert.False(OwnOff.Drops(4)); // KeepsBlasts: only pop_ends+missing's twin skips it
        Assert.False(OwnOff.Drops(5));
    }
}
