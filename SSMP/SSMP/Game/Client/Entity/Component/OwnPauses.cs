using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed stage object that waits a random time before it acts waits for the scene host's word
/// instead. The Ant Trapper's ground spikes (Spike Traps: Trapper Boss Spike, (1), (2), FSM Control) wait 0.35 to 0.65 s
/// in Trap Pause, and a copy got there three ways: given the host's state in Idle, or in Init at lag, or by her copy's own
/// TRAP when that came after the spike was switched on (2026-12-17_133218-pair2). Its own wait ran, and one that was the
/// shorter showed its dust, rose and shook up to 0.17 s before the host's (29 of 150 rises of 2026-12-17's rematch rows, 8
/// by more than 0.1 s; its hurting box follows the host's parts and was not early). Put back to Idle, which does nothing
/// but listen, it rises as it is given the host's Antic. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class OwnPauses {
    /// <summary>The pause a copy does not run. Compared before its name is read (a Unity name is a new string).</summary>
    public const string Pause = "Trap Pause";

    /// <summary>The state a copy that entered its own pause waits in, or null.</summary>
    public static string? Waits(string? state, string name, string fsm) =>
        state == Pause && fsm == "Control" && name.StartsWith("Trapper Boss Spike", StringComparison.Ordinal) && Follows()
            ? "Idle" : null;

    /// <summary>The switch the twin skips: the copy's own pause runs, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
