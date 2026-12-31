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
        // 0.7.4: Lace's two meetings
        harmony.Patch(AccessTools.Method(typeof(GetPlayerDataBool), nameof(GetPlayerDataBool.OnEnter)),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(ReadPrefix)),
            finalizer: new HarmonyMethod(typeof(OwnSeen), nameof(PutBack)));
        harmony.Patch(AccessTools.Method(typeof(DeactivateIfPlayerdataTrue), "ForceEvaluate"),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(ObjectPrefix)),
            finalizer: new HarmonyMethod(typeof(OwnSeen), nameof(PutBack)));
        harmony.Patch(AccessTools.Method(typeof(DeactivateIfPlayerdataFalse), nameof(DeactivateIfPlayerdataFalse.ForceEvaluate)),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(ObjectPrefix)),
            finalizer: new HarmonyMethod(typeof(OwnSeen), nameof(PutBack)));
        harmony.Patch(AccessTools.Method(typeof(QuestPlaymakerActions.BeginQuest), "DoQuestAction"),
            prefix: new HarmonyMethod(typeof(OwnSeen), nameof(QuestPrefix)));
        harmony.Patch(AccessTools.Method(typeof(ConvertBoolToString), nameof(ConvertBoolToString.OnEnter)),
            postfix: new HarmonyMethod(typeof(OwnSeen), nameof(LinePostfix)));
        harmony.Patch(AccessTools.Method(typeof(SetPlayerDataVariable), nameof(SetPlayerDataVariable.OnEnter)),
            postfix: new HarmonyMethod(typeof(OwnSeen), nameof(SetPostfix)));
        harmony.Patch(AccessTools.Method(typeof(SetBoolAction), nameof(SetBoolAction.OnEnter)),
            postfix: new HarmonyMethod(typeof(OwnSeen), nameof(SetBoolPostfix)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(GetIsCrestUnlocked), nameof(GetIsCrestUnlocked.IsTrue)),
            postfix: new HarmonyMethod(typeof(OwnSeen), nameof(CrestPostfix)));
    }

    /// <summary>Whether a missed scene plays at the player's own first visit. Not for one dead for good (0.7.4): it goes on
    /// with its friend, in the middle of the scene too.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // own_scenes' twin switches it off with a patch (it then reads false)
    public static bool Plays() => !Ghosts.Here;

    /// <summary>Whether everyone who rides down in the diving bell gets Ballow's full line.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // own_scenes+bell switches it off with a patch (it then reads false)
    public static bool TellsRiders() => true;

    /// <summary>Whether Bellhart's film gets its title at a first visit too, not only when missed (0.7.4).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // own_scenes+title switches it off with a patch (it then reads false)
    public static bool TitlesFirst() => true;

    /// <summary>Whether a player who closes the crest's message at the Pirate Captain's shrine after the other gets their
    /// hero back (0.7.4).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // probe_captain+late switches it off with a patch (it then reads false)
    public static bool TakesLateBack() => true;

    private static readonly WreckLine Wreck = new();

    /// <summary>Whether a scene played again for one more player leaves its quest as it is.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // own_scenes+quest switches it off with a patch (it then reads false)
    public static bool KeepsQuests() => true;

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

    private static void ReadPrefix(GetPlayerDataBool __instance, out FieldInfo? __state) {
        __state = null;
        if (__instance.boolName?.Value == WreckLine.Value) {
            if (__instance.Fsm?.GameObject?.name != WreckLine.Owner || PlayerData.instance is not { } save || !TellsRiders()) return;
            Wreck.Read(__instance.State?.Name, save);
            if (Wreck.Due) __state = Hide(save, WreckLine.Value);
            return;
        }

        if (__instance.boolName?.Value is not { } value || !OwnScenes.IsScene(value) ||
            __instance.Fsm?.GameObject is not { } owner || PlayerData.instance is not { } pd) return;
        if (Plays() && OwnSeenRule.HidesFromRead(pd.unlockedBossScenes, owner.scene.name, owner.name, value, pd.GetBool,
                pd.blackThreadWorld)) {
            __state = Hide(pd, value);
        }
    }

    /// <summary>A dead-for-good player's too: the door has taken their hero as well.</summary>
    private static void CrestPostfix(GetIsCrestUnlocked __instance, ref bool __result) {
        if (!__result || __instance.Fsm?.GameObject is not { } owner || !TakesLateBack() ||
            !OwnSeenRule.HidesCrest(owner.scene.name, owner.name, GameManager.SilentInstance?.entryGateName ?? "")) return;
        __result = false;
        Debug.Log("[BossRule] The captain's crest is unlocked by another player: this one's way back plays too");
    }

    private static void ObjectPrefix(MonoBehaviour __instance, string ___boolName, out FieldInfo? __state) {
        __state = null;
        if (Wreck.Due && ___boolName == WreckLine.Value && __instance.name == WreckLine.Loop) {
            __state = Hide(PlayerData.instance, WreckLine.Value);
            return;
        }

        if (___boolName is null || !OwnScenes.IsScene(___boolName) || PlayerData.instance is not { } pd || !Plays()) return;
        if (OwnSeenRule.HidesFromObject(pd.unlockedBossScenes, __instance.gameObject.scene.name, __instance.name, ___boolName,
                pd.blackThreadWorld) is { } value) {
            __state = Hide(pd, value);
        }
    }

    /// <summary>The gramophone's line is chosen; its script's own "heard" stays as it is, for it is saved for everyone.</summary>
    private static void LinePostfix(ConvertBoolToString __instance) {
        if (!Wreck.Due || __instance.Fsm?.GameObject?.name != WreckLine.Owner || PlayerData.instance is not { } save) return;
        if (Wreck.Take(__instance.State?.Name, save)) __instance.stringVariable.Value = __instance.falseString.Value;
    }

    private static bool QuestPrefix(QuestPlaymakerActions.BeginQuest __instance) {
        if (PlayerData.instance is not { } pd || !KeepsQuests() ||
            OwnSeenRule.BeginsQuest(__instance.Fsm?.GameObject?.name ?? "", pd.GetBool)) return true;
        __instance.Finish();
        return false;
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

    /// <summary>The title of a scene that plays (OwnSeenRule.BringsTitle) comes up as on a first visit: the scene
    /// waits for it for good, and the game shows none in the area the player is in already, nor in a visited one right
    /// after a join.</summary>
    private static void TitlePrefix(AreaTitleController __instance, out FieldInfo? __state) {
        __state = null;
        if (!Plays() || PlayerData.instance is not { } pd ||
            !OwnSeenRule.BringsTitle(pd.unlockedBossScenes, __instance.gameObject.scene.name, pd.GetBool, pd.blackThreadWorld,
                ClockFollow.Connected?.Invoke() == true && TitlesFirst())) return;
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
