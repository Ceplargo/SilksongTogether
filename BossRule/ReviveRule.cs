using System;
using System.Collections.Generic;
using System.Linq;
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
    /// (0.7.4) Whom a friend's Up gets up, of the downed players, each relative to them: the nearest within reach, but the
    /// one they are getting up already (helped) as long as that one is within reach. Null for none.
    /// </summary>
    public static ushort? Nearest(IEnumerable<(ushort Id, float Dx, float Dy)> downed, ushort? helped) =>
        downed.Where(d => Beside(d.Dx, d.Dy)).OrderBy(d => d.Id == helped ? -1f : d.Dx * d.Dx + d.Dy * d.Dy)
            .Select(d => (ushort?) d.Id).FirstOrDefault();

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

    private const float Half = 0.4f, Low = -0.8f, High = 0.8f;  // a standing hero, about its own place

    /// <summary>
    /// (0.7.4) Whether these traps' boxes leave a helper no clear side of one who lies here: each side reaches as far as a
    /// helper can get them up from, and takes in the lying one's own place, where a helper can always stand.
    /// </summary>
    public static bool NoClearSide(float x, float y, IReadOnlyCollection<(float Left, float Bottom, float Right, float Top)> traps) =>
        Hurts(x - ReachX - Half, x + Half, y, traps) && Hurts(x - Half, x + ReachX + Half, y, traps);

    private static bool Hurts(float from, float to, float y,
        IReadOnlyCollection<(float Left, float Bottom, float Right, float Top)> traps) =>
        traps.Any(t => t.Left < to && t.Right > from && t.Bottom < y + High && t.Top > y + Low);

    /// <summary>
    /// (0.7.4) Whether one who goes down in steam or a fan lies on their last safe ground, as after spikes: such a trap
    /// hurts again before a helper's hold is done (NOTES 3307). Not when that ground is in one too; beside one, or in a gap
    /// between two, a helper has room. Revive's twin +steam
    /// skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LeavesTrap(float x, float y, float safeX, float safeY,
        IReadOnlyCollection<(float Left, float Bottom, float Right, float Top)> traps) =>
        NoClearSide(x, y, traps) && !Hurts(safeX, safeX, safeY, traps);

    /// <summary>The revive check's twin skips it: outside a listed boss fight a last hit kills at once, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool GoesDown() => true;

    /// <summary>The revive check's second twin skips it: holding Up beside a downed friend does nothing.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool GetsUp() => true;

    /// <summary>Whether a quit asked for in the pause menu goes through, by the game's own test (UIManager.ReturnToMainMenu);
    /// a refused one leaves the player in the game (0.7.4).</summary>
    public static bool QuitGoes(bool disablePause, bool disableSaveQuit) => !disablePause && !disableSaveQuit;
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
