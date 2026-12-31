using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4253) An item on an enemy's body can be taken once, not once by each player. The body falls in every
/// game with its item on it, for a wish the players share: a Pilgrim's rags, a Choral Chambers pilgrim's cloak or a
/// Roach's guts (CorpseItems, taken by a press), and the Fine Pins on a chunk of a Song Reed's or a Song Pilgrim's
/// (SpecialQuestItemVariant). Read from every body the game ships: each has one item, always there, so there is no draw
/// to share. A take goes DropShare's way: the first counts, the other games' body is as after a take, and a take that
/// came second gives its item back. A kill is named by the enemy's SSMP number and the visit's (BreakDraws.Number); a body
/// that lay in a sack or a case (Shadow_08, Arborium_07) by its path.
/// A wish's reward on a stand (QuestRewardHolder; one in the game: the Great Gourmand's Pale Oil, Song_09b) goes the same
/// way, by its path: the game reads its saved bool only as the room loads, so each player could take one (NOTES 4073).
/// </summary>
internal static class BodyShare {
    /// <summary>Whether bodies are shared. Not inlined: body_once's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    private static readonly AccessTools.FieldRef<CorpseItems, GenericPickup?> PickupOf =
        AccessTools.FieldRefAccess<CorpseItems, GenericPickup?>("pickupObject");
    private static readonly AccessTools.FieldRef<CorpseItems, GameObject?> EffectOf =
        AccessTools.FieldRefAccess<CorpseItems, GameObject?>("pickupEffect");
    private static readonly System.Reflection.FieldInfo ItemsOf = AccessTools.Field(typeof(CorpseItems), "pickupItems");
    private static readonly System.Reflection.MethodInfo TakeOf = AccessTools.Method(typeof(CorpseItems), "DoPickupItems");
    private static readonly Func<GameObject, int>? NumberOf =
        AccessTools.Method(typeof(SSMP.Api.Client.ClientAddon).Assembly.GetType("SSMP.Game.Client.Entity.Entity"), "NumberOf") is { } found
            ? AccessTools.MethodDelegate<Func<GameObject, int>>(found) : null;

    // each body, and each chunk of one that holds a wish item, with the number of the enemy that left it
    private static readonly Dictionary<GameObject, int> Left = [];

    public static void Patch(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(EnemyDeathEffects), "EmitCorpse"),
            postfix: new HarmonyMethod(typeof(BodyShare), nameof(EmittedPostfix)));
        harmony.Patch(TakeOf, prefix: new HarmonyMethod(typeof(BodyShare), nameof(TakePrefix)),
            postfix: new HarmonyMethod(typeof(BodyShare), nameof(TakePostfix)));
        harmony.Patch(AccessTools.Method(typeof(QuestRewardHolder), "OnItemPickup"),
            postfix: new HarmonyMethod(typeof(BodyShare), nameof(HolderPostfix)));
    }

    private static string HolderId(QuestRewardHolder holder) =>
        BodyRule.Id(holder.gameObject.scene.name, BreakDraws.Number, PathOf(holder.transform));

    /// <summary>This player took a wish's reward off its stand.</summary>
    private static void HolderPostfix(QuestRewardHolder __instance, bool __result) {
        if (Shares() && __result && Traverse.Create(__instance).Field("quest").GetValue<FullQuestBase>() is { } quest) {
            DropShare.Took("", HolderId(__instance), quest.RewardItem);
        }
    }

    /// <summary>An enemy's SSMP number, the same in every game of the room; null for one SSMP does not share.</summary>
    public static int? EnemyNumber(GameObject enemy) => NumberOf?.Invoke(enemy) is { } number && number >= 0 ? number : null;

    /// <summary>An enemy has left its body, before the body's own start.</summary>
    private static void EmittedPostfix(EnemyDeathEffects __instance, GameObject? __result) {
        if (!__result || EnemyNumber(__instance.gameObject) is not { } number) return;
        foreach (var gone in Left.Keys.Where(b => !b).ToList()) Left.Remove(gone);
        if (__result!.TryGetComponent<CorpseItems>(out _)) Left[__result] = number;
        foreach (var chunk in __result.GetComponentsInChildren<SpecialQuestItemVariant>(true)) Left[chunk.gameObject] = number;
    }

    /// <summary>The name of the kill a body or a chunk is from; null for any other object.</summary>
    public static string? IdOf(GameObject body) {
        var room = GameManager.SilentInstance?.sceneName ?? "";
        if (Left.TryGetValue(body, out var number)) return BodyRule.Id(room, BreakDraws.Number, number.ToString());
        return body.GetComponent<CorpseItems>() && PathOf(body.transform) is var path && !path.Contains("(Clone)")
            ? BodyRule.Id(room, BreakDraws.Number, path) : null;
    }

    /// <summary>A press on a body: nothing if the other game took it while this hero bent down.</summary>
    private static bool TakePrefix(CorpseItems __instance, ref bool __result, out SavedItem? __state) {
        __state = null;
        if (!PickupOf(__instance)) {
            __result = true;
            return false;
        }

        if (ItemsOf.GetValue(__instance) is IList { Count: > 0 } items) __state = Traverse.Create(items[0]).Field("Item").GetValue<SavedItem>();
        return true;
    }

    private static void TakePostfix(CorpseItems __instance, bool __result, SavedItem? __state) {
        if (Shares() && __result && __state && IdOf(__instance.gameObject) is { } id) DropShare.Took("", id, __state);
    }

    /// <summary>Another game's first take: the body here is as after a take. False for any other drop.</summary>
    public static bool Received(string id) {
        if (!BodyRule.Is(id)) return false;
        if (!Shares()) return true;
        foreach (var body in UnityEngine.Object.FindObjectsByType<CorpseItems>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            if (PickupOf(body) is not { } pickup || !pickup || ItemsOf.GetValue(body) is not IList { Count: > 0 } items || IdOf(body.gameObject) != id) continue;
            var clip = Traverse.Create(items[0]).Field("PlayAnimOnPickup").GetValue<string>();
            if (!string.IsNullOrEmpty(clip) && body.TryGetComponent<tk2dSpriteAnimator>(out var animator)) animator.Play(clip);
            if (EffectOf(body) is { } effect && effect) {
                effect.SetActive(false);
                effect.SetActive(true);
            }

            items.Clear();
            TakeOf.Invoke(body, null);  // with no item left it only lets the pickup go
            pickup.SetActive(false);
            Debug.Log($"[BossRule] Another game took the item on {body.name} ({id}): it goes here");
        }

        foreach (var holder in UnityEngine.Object.FindObjectsByType<QuestRewardHolder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            if (HolderId(holder) != id) continue;
            // its saved bool comes from SSMP too, maybe after this; without it Refresh would put the reward out again
            PlayerData.instance.SetBool(Traverse.Create(holder).Field("pickupPdBool").GetValue<string>(), true);
            holder.Refresh();  // empty, and a hero already bending down gets nothing
            Debug.Log($"[BossRule] Another game took the reward on {holder.name} ({id}): it goes here");
        }

        return true;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
