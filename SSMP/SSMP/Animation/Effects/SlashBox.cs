using System.Runtime.CompilerServices;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7.2) When a copied slash's hit box goes on and off, as the game's own does (NailSlash): off as the slash
/// starts, on at its clip's first event, off at the second, and a "Bounce" event is neither.
/// </summary>
internal static class SlashBox {
    /// <summary>The switch of quick_swings+bounce: false counts the Wanderer's and the Shaman's "Bounce" event, so their
    /// down slash's box went off a third to a half too soon.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SkipsBounce() => true;

    /// <summary>The switch of quick_swings+early: false leaves the box as it was copied, on from the start while this
    /// game's own hero is in the middle of the same slash.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartsOff() => true;

    /// <summary>Whether a clip's event turns the box on or off (NailSlash.OnAnimationEventTriggered).</summary>
    public static bool Counts(string? eventInfo) => eventInfo != "Bounce" || !SkipsBounce();
}
