using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 looks) The followed objects whose update goes out at once as one of their hurt boxes switches. An update
/// went early for a place or a state alone, so a box switched on by the state's animation waited for the next regular
/// one, up to 67 ms: on the friend's screen Trobbio's trapdoor blasts rose on time, but their box opened 25 to 118 ms
/// after the host's, as high as 19 units where the host's began at 5 (155 blasts, 2026-12-20_020503 and
/// _021248-sweep-pair2): up to 72 ms behind the friend's own blast, and 0 in the middle case since (_032915). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class PartSends {
    /// <summary>The stage objects' names: these and one letter or digit, the fireworks and trapdoor bursts in both his
    /// fights. Only a followed stage object asks (ThrownComponent.StageFollowed), so no other enemy's thrown "Burst ..." is one.</summary>
    private static readonly string[] Names = ["Flare Glitter ", "Burst "];

    /// <summary>Whether this object's switched boxes go out at once.</summary>
    public static bool Lists(string name) => Array.Exists(Names, n => name.Length == n.Length + 1 && name.StartsWith(n, StringComparison.Ordinal));

    /// <summary>(0.7.4) Whether a part that switched goes out at once: of an object listed, or a hurt box of a thing an enemy
    /// flung (ThrownRule). A coal spear that bursts on a player told so a frame before its blast's box came on, for 0.06 s,
    /// and the next word came a tenth of a second later: the blast never hurt in the other game (17 of 18, NOTES 4089).
    /// </summary>
    public static bool GoesNow(bool listed, bool byRule, bool hurtBox) => listed || byRule && hurtBox;

    /// <summary>Whether a part is another way than the last update said. sent: that update's bits (null: none went yet,
    /// and the object's first goes at once anyway).</summary>
    public static bool Switched(byte[]? sent, int index, bool on) =>
        sent != null && PartBits.Carried(index) && PartBits.IsOn(sent, index) != on;

    /// <summary>The switch a twin skips (a skipped bool method returns false): a switched box waits for the next regular
    /// update again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool AtOnce() => true;
}
