using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed copy is not given a one-frame state its own FSM has already gone through to the state
/// it is in. The Dock Guard Slasher's Projectile (FSM Control): Launch is one frame (NextFrameEvent, FINISHED to Fly), and
/// Fly plays its spin loop (AudioPlayInState). The copy's own Launch came from its slasher's own Throw (THROW); the
/// scene host's update naming Launch came a frame or two later, while the copy was already in Fly, and Give set Launch
/// again: Fly again, the loop started twice, 20 to 30 ms apart (dock_guard_slasher_spin_projectile_loop_on_its_own
/// extra 1 or 2 in each of 4 whole rows, every order; 2026-12-09_074221-sweep-pair2's state log). A copy still
/// in Dormant is given Launch as before. (0.7 sounds A) The Ant Trapper's barbs (Trapper Barb Trap N, Intro Barb ...,
/// FSM Control): the copy's own Break Antic went to Break (coral_goomba_break_shell, enemy_bone_crack_1) and Break End;
/// the host's Break came about 0.09 s later and broke it again, both sounds twice (2026-12-09_132919-sweep's state log,
/// Trapper Barb Trap (4)). Those rows match by name prefix. (0.7 sounds B) The barbs' spread: Expand 1 ends on its
/// animation's event, 0.08 s in. A copy given Expand 2 before its own event got it inside Expand 2, which listens for one
/// too: its 1 s Wait was over at once, it went to Break Antic about 1 s early, and the host's Expand 3 took it back, so
/// its shake loop, and at times its break, played twice (35 of 252 barbs in 16 fights of Dec 9; the host's own 0 of 238).
/// So a copy in Expand 1 is left to its own event, and one already in Expand 2 is not given Expand 1 again (its rise
/// sound twice). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class PassedStates {
    /// <summary>Object name (or its start, Prefix), FSM, the state not given, the state the copy is in.</summary>
    private static readonly (string Name, bool Prefix, string Fsm, string State, string Next)[] Rows = [
        ("Projectile", false, "Control", "Launch", "Fly"),
        // (0.7.1 sounds B) a summoned fireball's one frame before its shot: given again after it, it would shoot twice
        ("Wisp Fireball(", true, "Control", "Fire Start", "Fire"),
        // (0.7.2, NOTES 3182) the Roachkeeper Chef's blobs: Launch turns their flying loop on, and Fall comes by itself
        ("Chef Maggot Blob", true, "Control", "Launch", "Fall"),
        ("Trapper Barb Trap", true, "Control", "Break", "Break End"),
        ("Intro Barb", true, "Control", "Break", "Break End"),
        ("Trapper Barb Trap", true, "Control", "Expand 1", "Expand 2"),
        ("Intro Barb", true, "Control", "Expand 1", "Expand 2"),
        ("Trapper Barb Trap", true, "Control", "Expand 2", "Expand 1"),
        ("Intro Barb", true, "Control", "Expand 2", "Expand 1")
    ];

    /// <summary>Whether the copy, in <paramref name="current"/>, already went through <paramref name="to"/> or goes there itself.</summary>
    public static bool Passed(string name, string fsm, string to, string current) {
        foreach (var row in Rows) {
            if (to == row.State && current == row.Next && fsm == row.Fsm &&
                (row.Prefix ? name.StartsWith(row.Name, StringComparison.Ordinal) : name == row.Name) && Skips()) return true;
        }

        return false;
    }

    /// <summary>The switch the twin skips: the host's state is set again, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Skips() => true;
}
