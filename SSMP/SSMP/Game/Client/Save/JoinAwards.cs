using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using MonoMod.RuntimeDetour;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.7.4) A join gives no achievement for what the save already holds: its tools, skills and crests are put in with the
/// game's own unlocks, and each of those reports its first and its count (FIRST_TOOL, ALL_CRESTS). Steam can't take an
/// achievement back. One that arrives later, while this player is in the game, still counts for them.
/// </summary>
internal static class JoinAwards {
    /// <summary>Whether a join's values are being put in; set by SaveManager.</summary>
    public static bool Joining;

    private static Hook? _toolHook;
    private static Hook? _crestHook;

    /// <summary>Not inlined: shared_achievements' +join twin skips it, and a join gives them, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Holds() => true;

    public static void Register() {
        try {
            _toolHook ??= new Hook(
                typeof(ToolItemManager).GetMethod(nameof(ToolItemManager.ReportToolUnlocked), [typeof(ToolItemType), typeof(bool)])!,
                (Action<ToolItemType, bool> orig, ToolItemType type, bool queue) => {
                    if (!Joining || !Holds()) orig(type, queue);
                });
            _crestHook ??= new Hook(
                typeof(ToolItemManager).GetMethod(nameof(ToolItemManager.ReportCrestUnlocked), BindingFlags.Public | BindingFlags.Static)!,
                (Action<bool> orig, bool report) => {
                    if (!Joining || !Holds()) orig(report);
                });
        } catch (Exception e) {
            Logger.Error($"Could not hook the unlock reports, a join gives the achievements of the tools the save holds:\n{e}");
        }
    }
}
