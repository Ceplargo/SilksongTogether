using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.1 hits) The game lists each loader of a room's boss scene and takes it off only once that scene loaded. A player
/// whose game left the room before that (the connection lost on a slow PC) kept the destroyed loader in the list, and the
/// next room load threw on it and never ended: no way back in without restarting the game (boss_ready's drop case,
/// 2026-12-19). Unity-free, so it is tested without the game.
/// </summary>
internal static class DeadLoads {
    /// <summary>Takes the destroyed loaders off the list, each one's scene given to <paramref name="release"/>; a live one
    /// still waiting for its scene stays.</summary>
    public static void Drop<T>(List<T> listed, Func<T, bool> destroyed, Action<T> release) {
        if (!DropsDestroyed()) return;
        for (var i = listed.Count - 1; i >= 0; i--) {
            var loader = listed[i];
            if (!destroyed(loader)) continue;
            listed.RemoveAt(i);
            release(loader);
        }
    }

    /// <summary>Not inlined: boss_ready's rejoin twin skips it, which gives false (they stay listed, as before 0.7.1).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DropsDestroyed() => true;
}
