using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 sounds B) One owner per source for a copy's in-state loops (AudioPlayInState: it plays on entering its
/// state and stops on leaving it). The game plays one loop through two states in a row so: the first state's exit stops
/// it and the second's entry plays it again, in one frame, so it plays straight through. A copy replays the second
/// state's play when the scene host's action arrives, which can come before the copy leaves the first state; that
/// state's stop then cut the loop for the rest of the second (Coral_11's drill loop, about 0.25 s early in 97 of 137
/// cycles, NOTES 1740's follow-up). Now a state's stop stops the source only while that state still owns it. Unity-free,
/// so SSMP.Tests tests it.
/// </summary>
internal static class InStateLoops {
    /// <summary>Each source's last in-state play (its owner), by source.</summary>
    private static readonly Dictionary<object, object> Owners = new();

    /// <summary>An in-state play took the source.</summary>
    public static void Take(object source, object owner) {
        if (Owners.Count >= 256) Owners.Clear(); // shortcut: a room holds far fewer looped sources; gone ones dropped
        Owners[source] = owner;
    }

    /// <summary>An in-state stop: whether it stops the source (it still owns it); it lets the source go then.</summary>
    public static bool Release(object source, object owner) {
        if (!OneOwner()) return true;
        if (!Owners.TryGetValue(source, out var current)) return true; // no owner kept (cleared): as the game
        if (!ReferenceEquals(current, owner)) return false;
        Owners.Remove(source);
        return true;
    }

    /// <summary>
    /// (coop, 0.7.1 hits, NOTES 2991) Whether an in-state play outlasts its state: an action before it had already sent the
    /// FSM on (now), so the state's exit, which stops the loop, came before the play. The scene host's game says so; a copy
    /// stopped the loop as it learned of the new state (the dying Cogwork Dancer's glitch loop, 2.4 s short).
    /// </summary>
    public static bool PlaysOn(string now, string state) => now != state;

    /// <summary>The switch in_state_loops' twin skips: every in-state stop stops its source again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool OneOwner() => true;
}
