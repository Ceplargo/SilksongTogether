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

    // its mirror: the friend's rock blew first, the follow switched its Explosion off on the host's old word and on again
    // when the host's start came (ownoff probe, 2026-12-11_010339 and 010340)
    [Fact]
    public void A_part_its_own_fsm_switched_on_while_the_host_still_shows_it_off_is_its_own_start() {
        Assert.True(OwnOff.TurnedOn(false, true, false));
        Assert.False(OwnOff.TurnedOn(true, true, false)); // the follow left it on: not a new start of its own
        Assert.False(OwnOff.TurnedOn(false, true, true)); // the host's word is on too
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
}
