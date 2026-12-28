using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using SSMP.Networking.Packet.Data;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.7.3) A player's move (an animation clip or a one-off effect: a swing, a parry, a landing) went in one
/// unreliable PlayerUpdate, and a lost packet lost it for good: 3 of 80 swings at 5 % loss (NOTES 3322). Each move now
/// carries its player's number and goes in <see cref="Sends"/> sends in a row, from the player's game and again from the
/// server to each other player; <see cref="MoveOrder"/> plays each number once. Each move is its own: a newer one never
/// replaces one still repeating, so a swing and its parry come together. Not thread-safe: the update managers call it
/// under their packet lock.
/// </summary>
internal sealed class MoveRepeats {
    /// <summary>How many sends in a row carry each move: the first and two repeats (17 ms apart at the high send rate).
    /// </summary>
    public const int Sends = AnimationRepeats.Sends;

    private readonly List<(ushort Player, AnimationInfo Move, int Left, long FirstMs)> _pending = [];

    /// <summary>Not inlined: the lost_move check's twin skips it, which gives false: each move goes in one send, as
    /// before, so a lost one stays lost.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool RepeatsMoves() => true;

    /// <summary>A player's new move, to go in the next <see cref="Sends"/> sends.</summary>
    public void Note(ushort player, AnimationInfo move) => _pending.Add((player, move, RepeatsMoves() ? Sends : 1, -1));

    /// <summary>Ends the repeats of this player's moves (null: of every player's), who changes rooms. A move not sent
    /// yet still goes once: a new room's first clip can be noted just before the room's own message.</summary>
    public void EndRepeats(ushort? player = null) {
        for (var i = _pending.Count - 1; i >= 0; i--) {
            var (of, move, _, firstMs) = _pending[i];
            if (player != null && of != player) continue;
            if (firstMs >= 0) _pending.RemoveAt(i);
            else _pending[i] = (of, move, 1, firstMs);
        }
    }

    /// <summary>Drops every move (the connection ended).</summary>
    public void Clear() => _pending.Clear();

    /// <summary>The time in milliseconds, for <see cref="Due"/> and <see cref="MoveOrder.Takes"/>.</summary>
    public static long NowMs => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

    /// <summary>Called once per send: the moves this send carries, in order; each one counts one send. A repeat says how
    /// long after the move's first send it goes, on top of the wait it came with.</summary>
    /// <param name="nowMs">The time in milliseconds, on any steady clock.</param>
    public List<(ushort Player, AnimationInfo Move)> Due(long nowMs) {
        var due = new List<(ushort Player, AnimationInfo Move)>(_pending.Count);
        var kept = 0;
        for (var i = 0; i < _pending.Count; i++) {
            var (player, move, left, firstMs) = _pending[i];
            due.Add((player, firstMs < 0 ? move : move.Aged(nowMs - firstMs)));
            if (left > 1) _pending[kept++] = (player, move, left - 1, firstMs < 0 ? nowMs : firstMs);
        }

        _pending.RemoveRange(kept, _pending.Count - kept);
        return due;
    }
}

/// <summary>
/// (coop, 0.7.3) Which of one player's moves are taken, in the server and again in each other player's game: each
/// number once, never an older one after a newer, and no repeat that comes too late to show (<see cref="MoveRepeats"/>).
/// Made new with the player's data, so a player who joins again and numbers from 0 again is taken.
/// </summary>
internal sealed class MoveOrder {
    /// <summary>A repeat this many milliseconds after its move's first send is dropped.</summary>
    public const int LateMs = 150;

    /// <summary>After this long with no move taken any number is new: the player moved on in another room, by more than
    /// half the numbers perhaps. A move's repeats come well within it.</summary>
    public const long KeepMs = 5000;

    private ushort _last;
    private long _lastMs = -KeepMs;

    /// <summary>Whether this move is to be played (or relayed) now.</summary>
    /// <param name="move">The move as it came.</param>
    /// <param name="nowMs">The time in milliseconds, on any steady clock.</param>
    public bool Takes(AnimationInfo move, long nowMs) {
        if (move.Age > LateMs) return false;
        if (nowMs - _lastMs < KeepMs && !ReceivedWindow.IsGreater(move.Number, _last)) return false;
        _last = move.Number;
        _lastMs = nowMs;
        return true;
    }
}
