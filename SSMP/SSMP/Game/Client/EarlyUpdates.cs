using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.4, print only) The enemy updates a game that comes into a room throws away, as they came before the room's
/// stored state (ClientManager.OnEntityUpdate, OnReliableEntityUpdate): one line per entry, with each enemy, what was
/// thrown away and how long before the state. One sent after the state that overtook it on the way is lost for that visit
/// (the Savage Beastfly at lag: one hit too much health for the friend who came back). One from before the entry is in the
/// state already, and the line can't tell the two apart. Unity-free, so it is tested without the game.
/// </summary>
internal sealed class EarlyUpdates {
    private readonly Dictionary<ushort, (float First, Dictionary<string, int> Kinds)> _seen = new();

    /// <summary>An update of that enemy was thrown away.</summary>
    public void Note(ushort id, string kind, float now) {
        if (!_seen.TryGetValue(id, out var seen)) _seen[id] = seen = (now, new Dictionary<string, int>());
        seen.Kinds[kind] = seen.Kinds.TryGetValue(kind, out var count) ? count + 1 : 1;
    }

    /// <summary>The player left the room: what came so far is not the next room's.</summary>
    public void Clear() => _seen.Clear();

    /// <summary>The stored state came: the line, or null when nothing of the enemies in it was thrown away.</summary>
    public string? Line(IEnumerable<ushort> inState, Func<ushort, string> name, float now) {
        var lines = inState.Where(_seen.ContainsKey).Select(id => $"{name(id)} ({id}): " +
            string.Join(", ", _seen[id].Kinds.Select(k => $"{k.Key} x{k.Value}")) +
            FormattableString.Invariant($", from {now - _seen[id].First:0.00} s before")).ToList();
        Clear();
        return lines.Count == 0 ? null : string.Join("; ", lines);
    }
}
