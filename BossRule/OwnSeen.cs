using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using SSMP.Game;
using UnityEngine;
using SetBoolAction = HutongGames.PlayMaker.Actions.SetPlayerDataBool; // the game has a component of this name too

namespace BossRule;

/// <summary>
/// (0.7.3) A story scene this game's player missed plays at their own first visit (OwnSeenRule): the shared value reads
/// "not yet" while that scene decides whether to play, and is put back in the same call, so nothing is sent and nobody
/// else reads it. This game's own run of the scene marks it seen in the player's own entries, which SSMP keeps with the
/// shared save.
/// </summary>
internal static class OwnSeen {
    public static void Apply(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(PlayerDataVariableTest), nameof(PlayerDataVariableTest.OnEnter)),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(TestPrefix)),
            finalizer: new HarmonyMethod(typeof(OwnSeen), nameof(PutBack)));
        harmony.Patch(AccessTools.Method(typeof(SceneAdditiveLoadConditional), "TryTestLoad"),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(LoaderPrefix)),
            finalizer: new HarmonyMethod(typeof(OwnSeen), nameof(PutBack)));
        harmony.Patch(AccessTools.Method(typeof(TestGameObjectActivator), "Evaluate"),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(SwitchPrefix)),
            finalizer: new HarmonyMethod(typeof(OwnSeen), nameof(PutBack)));
        harmony.Patch(AccessTools.Method(typeof(AreaTitleController), "Finish"),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(TitlePrefix)),
            finalizer: new HarmonyMethod(typeof(OwnSeen), nameof(PutBack)));
        harmony.Patch(AccessTools.Method(typeof(SetPlayerDataVariable), nameof(SetPlayerDataVariable.OnEnter)),
            postfix: new HarmonyMethod(typeof(OwnSeen), nameof(SetPostfix)));
        harmony.Patch(AccessTools.Method(typeof(SetBoolAction), nameof(SetBoolAction.OnEnter)),
            postfix: new HarmonyMethod(typeof(OwnSeen), nameof(SetBoolPostfix)));
    }

    /// <summary>Whether a missed scene plays at the player's own first visit.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // own_scenes' twin switches it off with a patch (it then reads false)
    public static bool Plays() => true;

    /// <summary>Whether this game's player has seen a catalog scene, so another player's run of it is not followed.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // own_scenes+pulled switches it off with a patch (it then reads false)
    public static bool Saw(CutsceneEntry? entry) =>
        Plays() && entry?.Values is { } values && PlayerData.instance is { } pd &&
        OwnSeenRule.Saw(pd.unlockedBossScenes, values, pd.GetBool);

    private static void TestPrefix(PlayerDataVariableTest __instance, out FieldInfo? __state) {
        __state = null;
        if (__instance.VariableName?.Value is not { } value || !OwnScenes.IsScene(value) ||
            __instance.Fsm?.GameObject is not { } owner || PlayerData.instance is not { } pd) return;
        if (Plays() && OwnSeenRule.HidesFromFsm(pd.unlockedBossScenes, owner.scene.name, owner.name, value,
                GameManager.SilentInstance?.entryGateName ?? "", pd.blackThreadWorld)) {
            __state = Hide(pd, value);
        }
    }

    private static void LoaderPrefix(string ___sceneNameToLoad, out FieldInfo? __state) {
        __state = PlayerData.instance is { } pd && Plays() &&
                  OwnSeenRule.HidesFromLoader(pd.unlockedBossScenes, ___sceneNameToLoad, pd.blackThreadWorld) is { } value
            ? Hide(pd, value)
            : null;
    }

    private static void SwitchPrefix(TestGameObjectActivator __instance, out FieldInfo? __state) {
        __state = PlayerData.instance is { } pd && Plays() &&
                  OwnSeenRule.HidesFromSwitch(pd.unlockedBossScenes, __instance.gameObject.scene.name, __instance.name,
                      GameManager.SilentInstance?.entryGateName ?? "", pd.blackThreadWorld) is { } value
            ? Hide(pd, value)
            : null;
    }

    /// <summary>The title of a scene that plays as the player's own first visit comes up as on a first visit: the scene
    /// waits for it for good, and the game shows none in the area the player is in already, nor in a visited one right
    /// after a join.</summary>
    private static void TitlePrefix(AreaTitleController __instance, out FieldInfo? __state) {
        __state = null;
        if (!Plays() || PlayerData.instance is not { } pd ||
            OwnSeenRule.HidesFromLoader(pd.unlockedBossScenes, __instance.gameObject.scene.name, pd.blackThreadWorld)
                is not { } value || !pd.GetBool(value)) return;
        var area = Traverse.Create(__instance).Field("currentAreaData"); // a private struct: Harmony cannot hand it over
        if (area.Field("Identifier").GetValue<string>() == pd.currentArea) pd.currentArea = "";
        if (area.Field("VisitedBool").GetValue<string>() is { Length: > 0 } visited) __state = Hide(pd, visited);
    }

    /// <summary>The value reads false from here to <see cref="PutBack"/>; null when it is false already.</summary>
    private static FieldInfo? Hide(PlayerData pd, string value) {
        if (!pd.GetBool(value)) return null;
        var field = typeof(PlayerData).GetField(value);
        field.SetValue(pd, false);
        Debug.Log($"[BossRule] {value} is set, but this player has not seen its scene: it may play here");
        return field;
    }

    /// <summary>A finalizer: also when the read threw.</summary>
    private static void PutBack(FieldInfo? __state) => __state?.SetValue(PlayerData.instance, true);

    private static void SetPostfix(SetPlayerDataVariable __instance) => WasSet(__instance.VariableName?.Value);

    private static void SetBoolPostfix(SetBoolAction __instance) => WasSet(__instance.boolName?.Value);

    /// <summary>This game's own script set a value: with a scene's, this player has seen it.</summary>
    private static void WasSet(string? value) {
        if (value is null || !OwnScenes.IsScene(value) ||
            PlayerData.instance is not { } pd || !pd.GetBool(value)) return;
        if (OwnScenes.MarkSeen(pd.unlockedBossScenes ??= [], value)) {
            Debug.Log($"[BossRule] This player has seen the scene of {value}");
        }
    }
}
