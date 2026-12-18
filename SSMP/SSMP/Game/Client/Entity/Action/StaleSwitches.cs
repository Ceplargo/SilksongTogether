using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 hits) A copy's switch-on of an attack that runs out by itself, applied long after its packet came. A
/// client's packet handlers run on the main thread (ThreadUtil), so while this game is frozen the packets that come wait,
/// and its first frame after applies the whole backlog. The Phantom's Dragoon Down so replayed after the friend's game
/// froze 1407 ms in her Drop Antic switched her Dragoon Blast on (it switches itself off: no reset on exit) about 1 s
/// after the host's had ended, its hero damagers with it (Looks' lag plan2 at lag 50, dragoon_blast, check 163). Such a
/// switch-on, of an object holding a hurt box and off in this game, is not played once its packet waited
/// <see cref="AfterS"/> or more here: the host's blast has run most of its about 1 s, and a missing tail is a smaller
/// difference than a whole blast where the host's has gone (dragoon_blast's stalled plunge). Network lag is not counted:
/// the wait runs from when the packet came. Unity-free, so it is tested without the game.
/// </summary>
internal static class StaleSwitches {
    /// <summary>Seconds a packet may wait in this game before its self-ending switch-ons are left out: half her blast,
    /// far past a normal frame's wait.</summary>
    public const double AfterS = 0.5;

    /// <summary>When the packet whose handlers run now came, in Stopwatch ticks; 0 outside a packet's handlers.</summary>
    private static long _came;

    /// <summary>The packet whose handlers run next came at <paramref name="came"/> (Stopwatch ticks; 0: none).</summary>
    public static void Applying(long came) => _came = came;

    /// <summary>How long the packet whose handlers run now waited in this game, in seconds (0 outside one).</summary>
    public static double WaitedS => _came == 0 ? 0 : (Stopwatch.GetTimestamp() - _came) / (double) Stopwatch.Frequency;

    /// <summary>Whether a switch replayed from a packet that waited <paramref name="waitedS"/> is left out: a switch-on
    /// (<paramref name="switchOn"/>) not switched back on its state's exit (<paramref name="resetOnExit"/>), of an object
    /// holding a hurt box (<paramref name="hurtBox"/>) and off here (<paramref name="isOn"/> false).</summary>
    public static bool Skips(double waitedS, bool switchOn, bool resetOnExit, bool hurtBox, bool isOn) =>
        waitedS >= AfterS && switchOn && !resetOnExit && hurtBox && !isOn && SkipsStale();

    /// <summary>Not inlined: dragoon_blast's twin skips it, which gives false (the switch-on plays, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SkipsStale() => true;
}
