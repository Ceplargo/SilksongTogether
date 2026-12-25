using System;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.2) Reviving's numbers (the decision "2026-12-24 A downed player can be revived by a friend"). Unity-free.
/// </summary>
internal static class ReviveRule {
    public const float ReviveS = 3f;    // a friend holds Up this long
    public const float WaitS = 30f;     // outside a listed boss fight, then the usual death
    public const float GiveUpS = 1f;    // Bind held this long gives up
    public const float SafeS = 2f;      // nothing hurts them after they get up
    public const int Masks = 3;
    public const float ReachX = 2f, ReachY = 2f;

    /// <summary>Whether a friend here, relative to the downed player, is beside them.</summary>
    public static bool Beside(float dx, float dy) => Math.Abs(dx) <= ReachX && Math.Abs(dy) <= ReachY;

    /// <summary>The revive check's twin skips it: outside a listed boss fight a last hit kills at once, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool GoesDown() => true;

    /// <summary>The revive check's second twin skips it: holding Up beside a downed friend does nothing.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool GetsUp() => true;
}

/// <summary>A button held for a time without a break.</summary>
internal sealed class HoldTimer(float needs) {
    public float Held { get; private set; }

    /// <summary>One frame of dt seconds: true once, on the frame the hold is long enough.</summary>
    public bool Step(bool holds, float dt) {
        Held = holds ? Held + dt : 0f;
        if (Held < needs) return false;
        Held = 0f;
        return true;
    }
}
