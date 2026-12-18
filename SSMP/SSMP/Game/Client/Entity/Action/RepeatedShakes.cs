using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 looks, C8) How long a copy's repeating shake (DoCameraShakeRepeating, V2) goes on: as the game's, until its
/// state leaves (ActionInState stops it) or its FSM's object is gone. It stopped after OldCap shakes, so Bonetown's
/// invasion rumble (Enemy Kill every 0.2 s for as long as its state lasts) stopped about 20 s in on the friend's screen
/// while the host's went on. Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class RepeatedShakes {
    /// <summary>The count cap the copy's repeating shake had before (the twin's).</summary>
    internal const int OldCap = 100;

    /// <summary>Whether the copy makes another shake, having made that many: while its FSM's object is there.</summary>
    internal static bool Continues(int made, bool objectLive) => objectLive && (made < OldCap || RepeatsPastOldCap());

    /// <summary>Not inlined: long_rumble's twin skips it, which gives false: the old cap of OldCap shakes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool RepeatsPastOldCap() => true;
}
