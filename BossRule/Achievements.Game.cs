using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

internal static partial class Achievements {
    /// <summary>Whether this session shares items; set by the client add-on.</summary>
    public static Func<bool>? ItemSharing;

    /// <summary>Another player's award runs here: it is not sent back.</summary>
    private static bool _taking;

    public static void Apply(Harmony harmony) => harmony.Patch(
        AccessTools.Method(typeof(AchievementHandler), nameof(AchievementHandler.AwardAchievementToPlayer)),
        prefix: new HarmonyMethod(typeof(Achievements), nameof(AwardPrefix)));

    /// <summary>Not inlined: shared_achievements' twin skips it in both games, and only the doer's game awards, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    private static bool Goes(string key) => Shares() && ForEveryone(key, ItemSharing?.Invoke() == true);

    // Before the game's own look at whether this player has it already: the others may not
    private static void AwardPrefix(string key) {
        if (_taking || DialogueHooks.Send == null || !Goes(key)) return;
        Debug.Log($"[BossRule] Achievement {key} awarded here, sent to the others");
        DialogueHooks.Share(DialogueShare.Encode(new EarnedNote(key)));
    }

    /// <summary>Another player's game awarded a key: this player gets it too.</summary>
    public static void Take(EarnedNote note) {
        if (!Goes(note.Key)) return;
        Debug.Log($"[BossRule] Achievement {note.Key} received, awarded here too");
        _taking = true;
        try {
            GameManager.SilentInstance?.AwardAchievement(note.Key);
        } finally {
            _taking = false;
        }
    }
}
