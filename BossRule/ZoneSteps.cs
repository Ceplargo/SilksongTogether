using System;
using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends) Which of a room's zones a player with no body steps into and out of. Unity-free.
/// </summary>
internal sealed class ZoneSteps<T> {
    private readonly HashSet<T> _in = new();

    /// <summary>One look: the zones at the place now. One is entered until it says that it holds the player: it can
    /// refuse, and forget them. One no longer there is left once.</summary>
    public void Look(HashSet<T> now, Func<T, bool> holds, Action<T> enter, Action<T> leave) {
        foreach (var zone in now) {
            if (!holds(zone)) enter(zone);
        }

        foreach (var zone in _in) {
            if (!now.Contains(zone)) leave(zone);
        }

        _in.Clear();
        _in.UnionWith(now);
    }
}
