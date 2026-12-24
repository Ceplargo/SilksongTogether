using System;
using System.Collections.Generic;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.7.1, NOTES 2896) A body's turn goes in <see cref="Sends"/> sends in a row, as its clip does
/// (<see cref="AnimationRepeats"/>). A lost packet took the Coral Judge's turn while a repeat of her clip still came and
/// raised her shield on her old side, until her facing's next send (0.06 to 0.14 s). Each send holds the whole facing,
/// so a repeat never turns her twice; a facing the same as the last goes once, as before. Not thread-safe: the update
/// managers call it under their packet lock.
/// </summary>
internal sealed class TurnRepeats<T> where T : class {
    public const int Sends = AnimationRepeats.Sends;

    private readonly Func<T, T, bool> _same;
    private readonly Dictionary<ushort, T> _last = new();
    private readonly Dictionary<ushort, (T value, int left)> _pending = new();
    private readonly List<(ushort Id, T Value)> _due = [];

    public TurnRepeats(Func<T, T, bool> same) => _same = same;

    /// <summary>A body's facing to write: in the next send, or the next <see cref="Sends"/> when it turned. One the same
    /// as a facing still repeating (the server's relay gets the scene host's repeats) does not start the count again.
    /// </summary>
    public void Note(ushort id, T value) {
        var turned = !_last.TryGetValue(id, out var last) || !_same(last, value);
        _last[id] = value;
        var left = turned && global::SSMP.Game.Client.Entity.ScaleRefresh.RepeatsTurns() ? Sends : 1;
        if (!turned && _pending.TryGetValue(id, out var pending)) left = System.Math.Max(left, pending.left);
        _pending[id] = (value, left);
    }

    /// <summary>Drops what is pending and what was last written: entity ids are a room's own.</summary>
    public void Clear() {
        _pending.Clear();
        _last.Clear();
    }

    /// <summary>Called once per send: the facings this send carries (read before the next call); each one counts one
    /// send.</summary>
    public List<(ushort Id, T Value)> Due() {
        _due.Clear();
        foreach (var (id, (value, _)) in _pending) _due.Add((id, value));
        foreach (var (id, _) in _due) {
            var left = _pending[id].left - 1;
            if (left <= 0) _pending.Remove(id);
            else _pending[id] = (_pending[id].value, left);
        }

        return _due;
    }
}
