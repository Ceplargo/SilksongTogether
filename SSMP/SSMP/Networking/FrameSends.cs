using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.7.1) One frame's entity data handed to an update manager at once (decision "2026-12-12 Per-frame entity
/// sends ship in 0.7.1"). An update manager's send thread takes its packet every 17 ms, not on the game's frames, and
/// each action used to add its data under the lock as it ran: a send that fell between two actions of one frame split
/// it, and the second half arrived a frame or two late (the Ant Queen's sickle loop restarting about 33 ms late on the
/// friend's screen, 124551-sweep-pair5; NOTES 2730). The same held for the server's relay of one received packet.
/// </summary>
internal static class FrameSends {
    /// <summary>The switch the twin skips (a skipped bool method returns false): each item goes as it comes, as before.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Together() => true;

    [ThreadStatic] private static bool _relaying;

    /// <summary>Whether this thread is relaying one received packet on the server (NetServer sets it around the
    /// packet's handlers, then hands each client's gathered data over).</summary>
    public static bool Relaying {
        get => _relaying;
        set => _relaying = value;
    }
}

/// <summary>
/// (coop, 0.7.1) An update manager's entity data, gathered: an item added while gathering waits here in order, and
/// <see cref="Flush"/> applies all of it under the update manager's lock, so one packet takes all of it or none. An
/// item added while not gathering is applied at once, as before. Unity-free, so it is tested without the game.
/// </summary>
internal sealed class FrameSends<T> where T : struct {
    private readonly object _sendLock;
    private readonly Action<T> _apply;
    private readonly List<T> _pending = [];

    /// <param name="sendLock">The update manager's lock, the one its send thread takes its packet under.</param>
    /// <param name="apply">Puts one item in the update manager's current packet (called under that lock).</param>
    public FrameSends(object sendLock, Action<T> apply) {
        _sendLock = sendLock;
        _apply = apply;
    }

    /// <summary>One item: kept for <see cref="Flush"/> while gathering, otherwise applied now.</summary>
    public void Add(in T item, bool gathering) {
        if (gathering && FrameSends.Together()) {
            lock (_pending) _pending.Add(item);
            return;
        }

        lock (_sendLock) _apply(item);
    }

    /// <summary>Every item kept since the last flush, applied in order under the update manager's lock.</summary>
    public void Flush() {
        lock (_sendLock) {
            lock (_pending) {
                try {
                    foreach (var item in _pending) {
                        _apply(item);
                    }
                } finally {
                    _pending.Clear();
                }
            }
        }
    }

    /// <summary>Every item kept, dropped (the connection ended).</summary>
    public void Clear() {
        lock (_pending) _pending.Clear();
    }
}
