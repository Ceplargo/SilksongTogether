using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4254) What a tool's kill leaves for the Huntress (Enemy Morsel Shredded, Speared, Seared) lies in every
/// game, flies the same way there, and can be taken once: SSMP readies it in each game by the killing hit
/// (HealthManagerComponent.QueueToolDrop), and each morsel is named here by the room, the visit's number, the enemy's and
/// which of its kills this is. A take then goes BodyShare's way: the first counts, and a take that came second is given back.
/// shortcut: a player who came in between two kills of one enemy that comes back in the same visit counts its kills from
/// one, so their morsels are not matched; send the count when an enemy a player hunts does so.
/// </summary>
internal static class MorselShare {
    /// <summary>Whether morsels are shared. Not inlined: morsels+own's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>(NOTES 4261) Whether an enemy's number is kept from its death. Not inlined: morsels+stun's twin switches it
    /// off with a patch, and it is asked of the enemy at its drop.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsNumber() => true;

    // each enemy's number as it last died: a stunned corpse drops 1 s after, the enemy's object long destroyed
    private static readonly ConditionalWeakTable<HealthManager, object> Died = new();

    // the kill whose morsels come out now, its enemy's number, and how many have
    private static string? _kill;
    private static int _number, _out;

    // this visit's kills of each enemy that left morsels
    private static readonly Dictionary<int, int> Kills = [];
    private static int _visit;

    public static void Patch(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(HealthManager), nameof(HealthManager.Die), [typeof(float?), typeof(AttackTypes),
                typeof(NailElements), typeof(GameObject), typeof(bool), typeof(float), typeof(bool), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(MorselShare), nameof(DiePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HealthManager), "SpawnQueuedItemDrop"),
            prefix: new HarmonyMethod(typeof(MorselShare), nameof(SpawnPrefix)),
            finalizer: new HarmonyMethod(typeof(MorselShare), nameof(SpawnFinalizer)));
    }

    private static void DiePrefix(HealthManager __instance) {
        Died.Remove(__instance);  // one that comes back dies by the number it has then
        if (BodyShare.EnemyNumber(__instance.gameObject) is { } number) Died.Add(__instance, number);
    }

    /// <summary>The number the enemy died by, or null: its drop is then as in the game alone.</summary>
    private static int? NumberOf(HealthManager enemy) =>
        KeepsNumber() ? Died.TryGetValue(enemy, out var number) ? (int)number : null
        : enemy ? BodyShare.EnemyNumber(enemy.gameObject) : null;

    /// <summary>The name of the morsel coming out now, or null for any other pickup.</summary>
    public static string? Next() => _kill == null ? null
        : BodyRule.Id(GameManager.instance.sceneName, BreakDraws.Number, $"{_kill}.{_out++}");

    private static void SpawnPrefix(HealthManager __instance, out Random.State __state) {
        __state = Random.state;
        _kill = null;
        try {
            if (!Shares() || NumberOf(__instance) is not { } number) return;
            if (_visit != BreakDraws.Number) Kills.Clear();
            _visit = BreakDraws.Number;
            Kills.TryGetValue(number, out var kill);
            (_kill, _number, _out) = ($"{number} drop {kill}", number, 0);
            Random.InitState(unchecked(SmashRule.PieceSeed(GameManager.instance.sceneName, _kill) + _visit));
        } catch (Exception e) {  // the enemy's own drops and the rest of its corpse's start come after this
            _kill = null;
            Debug.LogWarning($"[BossRule] A kill's morsels are not shared: {e.GetBaseException().Message}");
        }
    }

    private static void SpawnFinalizer(Random.State __state) {
        Random.state = __state;
        if (_kill != null && _out > 0) Kills[_number] = Kills.TryGetValue(_number, out var kill) ? kill + 1 : 1;
        _kill = null;
    }
}
