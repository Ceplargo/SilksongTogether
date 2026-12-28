using System;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) Which of a Drop Plat's two platforms falls next, in the Blue Angel's cave (FSM Control). Its Set Plats, one
/// frame before Drop Antic, puts it in Platform Falling, and no update of the scene host's names that step: the friend's
/// floor fell, rose and broke with Platform Falling empty, so its rise began 0.2 s early and its break was never heard or
/// felt (NOTES 3741). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class DropPlats {
    public const string Next = "Drop A Next";
    public const string Slot = "Platform Falling";

    /// <summary>The platform a copy given that state drops, or null where the state picks none.</summary>
    public static string? Falling(string name, string fsm, string to, bool aNext) =>
        fsm == "Control" && to is "Drop Antic" or "Drop Antic & Sink" && name.StartsWith("Drop Plat ", StringComparison.Ordinal)
            ? aNext ? "Platform A" : "Platform B"
            : null;
}
