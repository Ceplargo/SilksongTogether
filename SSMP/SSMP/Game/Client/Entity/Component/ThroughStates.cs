using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed copy given the scene host's state goes through the one-frame state that leads to it,
/// where that state plays the moment. The Bell Beast's DropBells (FSM Control): Air sends LAND below Ground Y to
/// Bounce Up, which plays the impact (AudioPlayRandom bell_impact_new_bell), sets the bell on the ground and its speed
/// up, and finishes into Bounce Air the same frame. The other games' copy stood on the floor above Ground Y, so its own
/// Air never landed, and Give set the host's Bounce Air straight from Air: no impact in 21 of 37 drops (Sounds A's
/// trace, 2026-12-07_130911-sweep). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class ThroughStates {
    /// <summary>Object name prefix, FSM, the copy's state ("*": any), the host's state given, the state to go through, and whether
    /// the host's state is given again by its next update (the state gone through does not finish into it the same
    /// frame).</summary>
    private static readonly (string Prefix, string Fsm, string From, string To, string Through, bool Again)[] Rows = [
        ("BoneBeast DropBell", "Control", "Air", "Bounce Air", "Bounce Up", false),
        // (0.7 looks) their fall starts in Drop, one frame between Antic and Air: it plays Pt Dust and Pt DustStart and
        // shows the bell. The copy's own Antic waits 1.25 s and the host's Air came after 1.17 to 1.24 s: no dust in 14 of
        // 14 drops (2026-12-16_203846-sweep)
        ("BoneBeast DropBell", "Control", "Antic", "Air", "Drop", false),
        // (0.7 sounds B, NOTES 1574) the Widow's diagonal shots (her harp's Spinner BellShot flings a bell down at 225 or
        // 315 degrees) land as the DropBells do: Launch Air sends LAND below Ground Y to Bounce, which plays the impact,
        // sets the bell on the ground and its speed up, and finishes into Air the same frame. The copy given Air from
        // Launch Air missed the impact in 21 of 129 landings (probe_harp_ring)
        ("Spinner AtkBell", "Control", "Launch Air", "Air", "Bounce", false),
        // (0.7 hits, NOTES 2687) the same shots start in Launch, which plays Pt Dust (its flying dust) and finishes into
        // Launch Air the same frame. A copy given Launch Air while still in Init, its first frame, flew without it: 3 of
        // 8 shots (2026-12-17_092516)
        ("Spinner AtkBell", "Control", "Init", "Launch Air", "Launch", false),
        // (0.7 sounds B, page v) the Bell Beast's AtkBells: Launched Up sends LAND at Ground Y to First Bounce, which plays
        // bell_ball_bounce, and goes on to In Air the next frame. Given In Air above the ground (the host's update before
        // its own landing), the copy landed in In Air and played Bounce's impact in its place, 0.042 s after the host's
        // ball bounce (the mini PC's run 2026-12-08_221320, both bells)
        ("BoneBeast AtkBell", "Control", "Launched Up", "In Air", "First Bounce", false),
        // (0.7 sounds B, page v) at lag the host's First Bounce, In Air and landing again (Bounce: bell_impact_new_bell)
        // came 59 ms apart, inside one update: the copy given Bounce from Launched Up rang the impact and no ball bounce
        // (2026-12-09_033650, host first, lag 50: 1 of 16 lag Bursts). It goes through First Bounce, and the host's
        // next update, still Bounce, gives the impact from In Air
        ("BoneBeast AtkBell", "Control", "Launched Up", "Bounce", "First Bounce", true),
        // (0.7 sounds A, NOTES 1773) the Ant Trapper's barbs: Throw Out waits 0.75 s, then Set Effect plays
        // bone_crawler_spikes, spawns its Radial Burst Effect and finishes into Set the same frame. The other games' copy,
        // switched on by the follow after the host's left Dormant, ran its Throw Out late and was given Set from it: 1
        // of 24 spikes played there at lag 50 (2026-12-09_051053-sweep)
        ("Trapper Barb Trap", "Control", "Throw Out", "Set", "Set Effect", false),
        ("Intro Barb", "Control", "Throw Out", "Set", "Set Effect", false),
        // (0.7 sounds B) and one that landed inside a neighbour's blast: the host's Set lasted 0.01 s, so its update named
        // Antic (2026-12-17_104403-sweep-pair2, Intro Barb RB); the next update gives the Antic from Set
        ("Trapper Barb Trap", "Control", "Throw Out", "Antic", "Set Effect", true),
        ("Intro Barb", "Control", "Throw Out", "Antic", "Set Effect", true),
        // (0.7 sounds A, NOTES 1773) her ground spikes (Spike Traps): L, M or R -> Antic Sfx (bone_worm_antic_1) -> Antic
        // (0.75 s) -> Attack Sfx (spike_trap_new_spikes_rise) -> Spikes Up, each Sfx state one frame. The other games'
        // copy runs its own random Trap Pause, so the host's Antic or Spikes Up came while it was in another state: the
        // host's game played the sound just before either, wherever the copy was. Spike (1) only: each Sfx state plays
        // only if its Play Sfx is set, which the host's game has on that one alone (set from outside the FSM, and not
        // given here), so the other two went through and rang in the friend's (4 antics against 2, 2026-12-09_052749)
        ("Trapper Boss Spike (1)", "Control", "*", "Antic", "Antic Sfx", false),
        ("Trapper Boss Spike (1)", "Control", "*", "Spikes Up", "Attack Sfx", false)
    ];

    /// <summary>The state to set in place of <paramref name="to"/>, or null to set <paramref name="to"/> itself.</summary>
    public static string? Through(string name, string fsm, string from, string to) {
        foreach (var row in Rows) {
            if (name.StartsWith(row.Prefix, StringComparison.Ordinal) && fsm == row.Fsm && (row.From == "*" || from == row.From) &&
                to == row.To && Goes()) {
                return row.Through;
            }
        }

        return null;
    }

    /// <summary>Whether the host's state <paramref name="to"/>, set through another state, is given again by its next
    /// update.</summary>
    public static bool Again(string name, string fsm, string from, string to) {
        foreach (var row in Rows) {
            if (name.StartsWith(row.Prefix, StringComparison.Ordinal) && fsm == row.Fsm && (row.From == "*" || from == row.From) &&
                to == row.To) {
                return row.Again;
            }
        }

        return false;
    }

    /// <summary>The switch a twin skips: the host's state is set straight again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Goes() => true;
}
