using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3803) A rest at a bench brings the room's enemies back whoever rests. The game does it for the bay's gulls,
/// prawns and others (RespawnEnemyInScene), in the resting player's game alone; the enemies are real only in the game that
/// runs the room. So a player's rest in a room another game runs is told to that game, and its enemies answer it as they
/// answer its own player's (SSMP's BenchRespawns says which do).
/// </summary>
internal static class BenchRests {
    public const string Prefix = "Rested";
    private const string Event = "BENCHREST";

    /// <summary>Sends to the room's other players; whether one is there, and whether this game runs the room. Set by the
    /// client add-on.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? Company, SceneHost;

    private static readonly MethodInfo Respawn = AccessTools.Method(typeof(RespawnEnemyInScene), "Respawn");
    private static readonly AccessTools.FieldRef<RespawnEnemyInScene, EventRegister> Register =
        AccessTools.FieldRefAccess<RespawnEnemyInScene, EventRegister>("benchRestRegister");
    private static HeroController? _hero;

    /// <summary>The switch bench_copies+relay turns off: only the runner's own rest brings them back.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>Once per frame: each new hero listens for its own rests.</summary>
    public static void Tick() {
        if (HeroController.SilentInstance is not { } hero || hero == _hero) return;
        _hero = hero;
        EventRegister.GetRegisterGuaranteed(hero.gameObject, Event).ReceivedEvent += Rested;
    }

    private static void Rested() {
        if (Company?.Invoke() != true || SceneHost?.Invoke() != false || !Shares()) return;
        Send?.Invoke(GameManager.SilentInstance.sceneName, Prefix);
    }

    /// <summary>A player rested in that room.</summary>
    public static void Heard(string room) {
        if (room != GameManager.SilentInstance?.sceneName || SceneHost?.Invoke() != true || !Shares()) return;
        var all = UnityEngine.Object.FindObjectsByType<RespawnEnemyInScene>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        // one that never woke (its group is still off) hears no rest in the game alone either
        foreach (var enemy in all.Where(e => !e.gameObject.activeInHierarchy && Register(e))) Respawn.Invoke(enemy, null);
        if (all.Length > 0) Debug.Log("[BossRule] Another player rested in this room: its enemies come back");
    }
}
