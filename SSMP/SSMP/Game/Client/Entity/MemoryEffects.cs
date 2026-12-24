using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.1 looks) An enemy that shows other hit sparks and another death burst in a memory swaps its two effect
/// profiles in its FSM's first state, "Set Memory Version", which leaves at its own test in any map zone but MEMORY (the
/// Coral Conch Driller and the Coral Conch Shooter Heavy). A copy never runs that state, nor does an original a takeover
/// puts straight into the last scene host's state, so in Memory_Coral_Tower the other game showed the ordinary threaded
/// spark and burst for each coral one (memory_sparks, 2026-12-22). Both now take what the state's actions hold, as far as
/// the state gets (EntityInitializer.InitializeFsm runs on both). Unity-free, so it is tested without the game.
/// </summary>
internal static class MemoryEffects {
    private const string State = "Set Memory Version";

    /// <summary>The state's actions the game would run here: up to the first that leaves it, none of another state's.</summary>
    internal static IEnumerable<T> Reached<T>(string state, IEnumerable<T> actions, Func<T, bool> leaves) =>
        state == State && Takes() ? actions.TakeWhile(action => !leaves(action)) : [];

    /// <summary>Whether a test leaves its state: by the event it sends when it holds, or when it doesn't.</summary>
    internal static bool Leaves(bool holds, string? ifTrue, string? ifFalse) =>
        !string.IsNullOrEmpty(holds ? ifTrue : ifFalse);

    /// <summary>Not inlined: memory_sparks' twin skips it, which gives false (the ordinary effects, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Takes() => true;
}
