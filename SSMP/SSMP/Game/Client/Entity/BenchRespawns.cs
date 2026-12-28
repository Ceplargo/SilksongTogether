using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3) The game brings some enemies back at a bench rest in their own room (RespawnEnemyInScene), each one that
/// was ever on. A copy is set up as its room loads, so it answered the rest too, in the resting player's game alone:
/// Bay_Fort_12's three gulls at a grave that isn't there yet came up on that player's screen, with nothing behind them
/// in the game that runs the room. A copy follows that game. In the game alone none comes back in sight: from its room's
/// bench no such enemy's home is on screen, and one whose body is stays dead. Another player can stand at either, so it
/// stays dead then too, until the next rest. Unity-free, so it is tested without the game.
/// </summary>
internal static class BenchRespawns {
    /// <summary>Whether an enemy's object answers a bench rest: the original in the game that runs its room, and anything
    /// that is no enemy of SSMP's.</summary>
    public static bool Answers(bool copy, bool original, bool controlled) =>
        !copy && !(original && controlled) || !CopiesWait();

    // half a screen (14.6 by 8.3) and some more, as the camera doesn't always stand on its player
    private const float SightX = 20f, SightY = 13f;

    /// <summary>Whether a player of the room can see that place.</summary>
    public static bool Seen(IEnumerable<(float X, float Y)> players, float x, float y) =>
        players.Any(p => System.Math.Abs(p.X - x) < SightX && System.Math.Abs(p.Y - y) < SightY);

    /// <summary>Not inlined: bench_copies+seen skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StaysUnseen() => true;

    /// <summary>Whether a dead copy comes back to life as the scene host's enemy does. Not inlined: bench_copies+copy
    /// skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CopiesRevive() => true;

    /// <summary>Not inlined: bench_copies' twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CopiesWait() => true;
}
