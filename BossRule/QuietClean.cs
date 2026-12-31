using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4003, 4206) Cleans up this game's memory early (QuietCleanRule) as its own player opens the inventory, the
/// map or the pause menu, or has just sat down on a bench, with the call the game itself uses. Only while playing together:
/// the game alone makes next to no garbage.
/// </summary>
internal static class QuietClean {
    /// <summary>Whether this game is in a session, and whether it runs its room. Set by the client add-on.</summary>
    public static Func<bool>? Connected, SceneHost;

    private static double _last = double.NegativeInfinity, _left;
    private static GameManager? _game;
    private static HeroController? _hero;

    public static void Apply(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(GameMap), nameof(GameMap.TryOpenQuickMap)),
            postfix: new HarmonyMethod(typeof(QuietClean), nameof(MapPostfix)));

    /// <summary>The switch quiet_clean's twin turns off: the game cleans up only once its memory is full.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Cleans() => true;

    /// <summary>Once per frame: each new game and hero is listened to for their menus and benches.</summary>
    public static void Tick() {
        if (GameManager.SilentInstance is { } game && game != _game) {
            _game = game;
            game.GamePausedChange += on => { if (on) Moment("menu"); };  // the inventory and the pause menu alike
        }
        if (HeroController.SilentInstance is { } hero && hero != _hero) {
            _hero = hero;
            EventRegister.GetRegisterGuaranteed(hero.gameObject, "BENCHREST").ReceivedEvent += () => Moment("bench");
        }
    }

    private static void MapPostfix(bool __result) {
        if (__result) Moment("map");
    }

    private static void Moment(string what) {
        if (Connected?.Invoke() != true || _hero == null || !Cleans()) return;
        var heap = GCManager.GetMonoHeapUsage() / 1048576.0;
        if (!QuietCleanRule.Due(heap, GCManager.HeapUsageThreshold, _left, Time.realtimeSinceStartupAsDouble - _last) ||
            Busy(what)) return;
        _last = Time.realtimeSinceStartupAsDouble;
        GCManager.ForceCollect();
        _left = GCManager.GetMonoHeapUsage() / 1048576.0;
        Debug.Log($"[BossRule] Memory cleaned up at the {what}: {heap:0} to {_left:0} MB " +
                  $"in {(Time.realtimeSinceStartupAsDouble - _last) * 1000:0} ms");
    }

    /// <summary>Held, down or in a fight. The map holds its own player, and opens for nobody who is held already.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // quiet_clean+fight skips it
    private static bool Busy(string what) {
        var hero = _hero!;
        if (CutsceneFollower.Down() || what != "map" && hero.controlReqlinquished && !PlayerData.instance.atBench ||
            Spectate.FightOnIn(_game!.sceneName) ||
            RoomScan.All<BattleScene>().Any(b => StartGate.BattleStarted(b) && !StartGate.BattleCompleted(b))) return true;
        var friends = new List<GameObject>();
        HiddenAreas.Friends?.Invoke(friends);
        return QuietCleanRule.Fight(SceneHost?.Invoke() == true, At(hero), friends.Select(At),
            HealthManager.EnumerateActiveEnemies().Where(e => e != null && !e.isDead && e.hp > 0).Select(At));
    }

    private static (float X, float Y) At(Component thing) => At(thing.gameObject);

    private static (float X, float Y) At(GameObject thing) => (thing.transform.position.x, thing.transform.position.y);
}
