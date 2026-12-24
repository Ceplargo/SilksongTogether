using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7 hits) A waiting Mite Trap springs on every player (MiteTraps). In a game that follows the room, SSMP's copy of
/// the trap has only its FSM off: its own trigger count still takes in this game's hero, and leaves out a dead or
/// hazard-dying one as the game does. It tells the room the trap's place, and the game that runs the trap sends it SPRING.
/// The trap's Hero? state is left alone: it holds its own game's hero, which is not the one that stepped in.
/// </summary>
internal static class MiteTrapFollow {
    public const string Prefix = "MiteTrap:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>The switch mite_trap's twin turns off (a skipped bool method returns false): only its own game's hero
    /// springs a trap.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    /// <summary>Harmony postfix on TrackTriggerObjects.OnTriggerEnter2D: a trap's count took in this game's hero.</summary>
    public static void EnterPostfix(TrackTriggerObjects __instance, Collider2D collision) {
        if (Send == null || HeroController.SilentInstance is not { } hero || !hero ||
            !collision.transform.IsChildOf(hero.transform) || !MiteTraps.IsTrap(__instance.name) ||
            !__instance.insideObjectsList.Contains(collision.gameObject) || !Follows() ||
            GameManager.SilentInstance?.sceneName is not { } scene) return;
        var c = hero.cState;
        if (!MiteTraps.Tells(Control(__instance) is { enabled: true }, c.dead, c.hazardDeath, c.hazardRespawning,
                c.transitioning)) return;
        // the copy stands at the scene's root: the path the other games know is the original's, off beside it here
        var at = __instance.transform.position;
        var name = __instance.name.Replace("(Clone)", "");
        var own = Traps(true).Where(t => t.name == name)
            .FirstOrDefault(t => MiteTraps.Close(t.transform.position.x - at.x, t.transform.position.y - at.y));
        if (own == null) {
            Debug.Log($"[BossRule] Mite Trap stepped in here, its original not found: {name} at {at} ({scene})");
            return;
        }

        Debug.Log($"[BossRule] Mite Trap stepped in here: {PathOf(own.transform)} at {at} ({scene})");
        var word = MiteTraps.Text(at.x, at.y, MiteTraps.Shared(PathOf(own.transform)));
        MiteTrapHold.Entered(__instance, scene, word);
        Send(scene, Prefix + word);
    }

    /// <summary>Another player stepped into a trap: that one springs if it waits and this game runs it.</summary>
    public static void Echo(string text) {
        if (MiteTraps.Parse(text) is not var (x, y, path) || !Follows()) return;
        foreach (var trap in Traps(false)) {
            if (Control(trap) is not { } fsm) continue;
            var at = trap.transform.position;
            if (!MiteTraps.Springs(fsm.enabled, fsm.ActiveStateName, MiteTraps.Shared(PathOf(trap.transform)) == path,
                    at.x - x, at.y - y))
                continue;
            Debug.Log($"[BossRule] Mite Trap sprung by the room: {path} at {at}");
            fsm.SendEvent(MiteTraps.Event);
            return;
        }

        Debug.Log($"[BossRule] Mite Trap stepped in elsewhere, none waits here: {path} at ({x}, {y})");
    }

    /// <summary>This room's traps, the switched-off ones too if asked.</summary>
    private static IEnumerable<TrackTriggerObjects> Traps(bool inactive) =>
        from i in Enumerable.Range(0, SceneManager.sceneCount)
        let s = SceneManager.GetSceneAt(i)
        where s.isLoaded && s.name != "DontDestroyOnLoad"
        from root in s.GetRootGameObjects()
        from trap in root.GetComponentsInChildren<TrackTriggerObjects>(inactive)
        where MiteTraps.IsTrap(trap.name)
        select trap;

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    private static PlayMakerFSM? Control(TrackTriggerObjects trap) {
        foreach (var fsm in trap.GetComponents<PlayMakerFSM>())
            if (fsm.FsmName == "Control") return fsm;
        return null;
    }
}
