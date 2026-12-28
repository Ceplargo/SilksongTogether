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
    public const float ReachX = 2f, ReachY = 2.5f;  // (0.7.3) the Blue Angel's platforms stand 2.1 above the water
    private const float ScreenX = 30f, ScreenY = 17f;  // the width and height one screen shows

    /// <summary>Whether a friend here, relative to the downed player, is beside them.</summary>
    public static bool Beside(float dx, float dy) => Math.Abs(dx) <= ReachX && Math.Abs(dy) <= ReachY;

    /// <summary>
    /// (0.7.3) Whether a player who goes down over water floats there: their last safe ground, relative to them, is off
    /// the screen. The Blue Angel's arena is all water, its last safe ground the room's door 90 steps above.
    /// Not in water that takes a swimmer's silk (maggots): a friend there soon has too little for a revive.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]  // so angel_grab's twin can skip it
    public static bool Floats(float dx, float dy, bool takesSilk, bool salt) =>
        !takesSilk && (Math.Abs(dx) > ScreenX && !(salt && SaltSinks()) || Math.Abs(dy) > ScreenY);

    /// <summary>
    /// (0.7.3) Whether the ground under a last safe place is the water's floor, where no friend reaches: that place was a
    /// platform the Blue Angel has broken since. The body floats over it. Twin +sunk skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Sinks(float groundY, float surfaceY) => surfaceY - groundY > ReachY;

    /// <summary>
    /// In salt water, the open sea, only the height counts: its current takes a helper off the body before the hold is
    /// done, and the salt then kills both (NOTES 3863). Revive's twin +salt skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SaltSinks() => true;

    /// <summary>Whether one who gets up starts with no salt: with it, the next touch of the sea kills. Twin +salted.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WashesSalt() => true;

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
