using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class ThrownSendsTests {
    [Fact]
    public void An_object_in_the_room_matters() {
        Assert.True(ThrownSends.Matters(60f, 8f, 120f));
        Assert.True(ThrownSends.Matters(60f, -5f, 120f));  // just under the floor, where a bell lands
        Assert.True(ThrownSends.Matters(60f, 400f, 120f));  // thrown high: it may fall back
    }

    [Fact]
    public void An_object_fallen_far_below_the_room_does_not() {
        // the Widow's bell that fell on, still active, in the final candidate's sweep (widow_bells' fallen-out case)
        Assert.False(ThrownSends.Matters(230f, -1188901.9f, 300f));
        Assert.False(ThrownSends.Matters(60f, -ThrownSends.Margin - 1f, 120f));
    }

    [Fact]
    public void An_object_flown_far_past_either_side_does_not() {
        Assert.False(ThrownSends.Matters(-ThrownSends.Margin - 1f, 8f, 120f));
        Assert.False(ThrownSends.Matters(120f + ThrownSends.Margin + 1f, 8f, 120f));
    }

    [Fact]
    public void The_Last_Judges_flame_wave_runs_on_past_the_line() {
        // (0.7 sounds B, NOTES 1570) it rings 0.75 s into its Flare, past x 82 in Coral_Judge_Arena
        Assert.True(ThrownSends.RunsOn("Last Judge Flame Wave(Clone)", 8f));
        Assert.False(ThrownSends.RunsOn("Last Judge Censer(Clone)", 8f));
    }

    [Fact]
    public void The_Last_Judges_stomp_wave_runs_on_past_the_line() {
        // (0.7 looks, NOTES 2780) the steam it left in the room goes with it: ended at the line, 0.7 s after the stomp
        Assert.True(ThrownSends.RunsOn("Last Judge Stomp Wave(Clone)", 8f));
    }

    [Fact]
    public void The_Widows_bell_runs_on_below_the_line_as_deep_as_it_falls_in_play() {
        // (0.7 hits, NOTES 2687) it recycles itself 1 s after it lands, by y -72; ended at -20, its rock dust went
        // 0.5 s before the host's
        Assert.True(ThrownSends.RunsOn("Spinner AtkBell(Clone)", -72f));
        Assert.False(ThrownSends.RunsOn("Spinner AtkBell(Clone)", -ThrownSends.Deepest - 1f)); // one that falls for good
    }

    [Fact]
    public void A_dead_pirates_loose_cannon_is_sent_until_it_blows_under_the_sea() {
        // Bay_Armada, 2026-12-26: it blew at y -28.5 and -27.2 in the scene host's game alone
        Assert.True(ThrownSends.RunsOn("Cannon", -28.5f));
        Assert.True(ThrownSends.RunsOn("Cannonball", -28.5f));
    }

    [Fact]
    public void A_shot_cannonball_is_sent_below_the_room_until_it_bursts() {
        // Bay_Fort_03, 2026-12-27_020604-enemies-pair2 and _020706-enemies: it burst at y -75.5 in the room's game alone
        Assert.True(ThrownSends.RunsOn("Bay Pirate Cannonball(Clone)", -75.5f));
        Assert.False(ThrownSends.RunsOn("Bay Pirate Cannonball(Clone)", -ThrownSends.Deepest - 1f));
        Assert.False(ThrownSends.RunsOn("Bay Pirate Bomb(Clone)", -75.5f)); // no other thrown thing
    }

    [Fact]
    public void The_Widows_bells_End_Pause_goes_out_at_once() {
        // (0.7 sounds B, NOTES 1573) her bell's one-frame End Pause at its spawn rang in the scene host's game alone
        Assert.True(ThrownSends.AtOnce("Spinner AtkBell(Clone)", "Control", "End Pause"));
        Assert.False(ThrownSends.AtOnce("Spinner AtkBell(Clone)", "Control", "Air"));
        Assert.False(ThrownSends.AtOnce("BoneBeast AtkBell(Clone)", "Control", "End Pause"));
    }

    [Fact]
    public void An_update_counts_its_objects_in_a_byte() {
        Assert.Equal(255, ThrownSends.MaxSent);
    }

    [Fact]
    public void A_burst_of_prunes_is_named_a_bounded_number_of_times() {
        // 200 objects pruned at once: each update names at most MaxPruned, each number PrunedSends times, then none
        var pending = new System.Collections.Generic.Dictionary<byte, int>();
        for (var n = 1; n <= 200; n++) pending[(byte) n] = ThrownSends.PrunedSends;
        var named = new System.Collections.Generic.Dictionary<byte, int>();
        var said = new System.Collections.Generic.List<byte>();
        for (var update = 0; update < 1000 && pending.Count > 0; update++) {
            ThrownSends.Say(pending, said);
            Assert.InRange(said.Count, 1, ThrownSends.MaxPruned);
            foreach (var n in said) named[n] = (named.TryGetValue(n, out var c) ? c : 0) + 1;
        }

        Assert.Empty(pending);
        Assert.Equal(200, named.Count);
        Assert.All(named.Values, count => Assert.Equal(ThrownSends.PrunedSends, count));
        ThrownSends.Say(pending, said);
        Assert.Empty(said);
    }
}
