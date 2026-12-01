using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.4 world Task 7) A TempPressurePlate (Dock_15's steam door plate) goes down under the local hero and fires
/// Activated, which opens its TempGate, in that game only: the door opened in the presser's game alone, for either
/// presser (probe_t7_gates). The game whose plate went down tells the room at the end of its drop (PreActivate, its
/// Activate gateOpenDelay later); every other game there whose same plate is still up drops it the same way (its own
/// drop, PreActivate, then Activate), so its door opens too, at about the same moment. Each game's door then closes on
/// its own clock, kept open while its own hero is in range, as in the game alone.
/// (0.5 world B) A TrapPressurePlate (Slab_13's spike_trap_slab_jail) the same way: its TrackTriggerObjects sees only the
/// local hero, and its Drop's OnPressed raises its spikes, so they rose in the presser's game alone, damager and all (the
/// all-rooms walk, both orders: the other game's 7 of 7 missing). The game whose own hero starts its drop tells the room;
/// every other game whose same plate is not dropping runs the same drop, which rises again after its delay unless its own
/// hero stands on it, as in the game alone.
/// </summary>
internal static class PlateFollow {
    public const string Prefix = "Plate:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    // plates dropped by another game's word: their PreActivate, at the drop's end, tells no one back
    private static readonly HashSet<TempPressurePlate> Echoed = new();
    private static readonly MethodInfo Drop = AccessTools.Method(typeof(PressurePlateBase), "StartDrop");
    private static readonly AccessTools.FieldRef<TempPressurePlate, bool> Down =
        AccessTools.FieldRefAccess<TempPressurePlate, bool>("isActivated");
    private static readonly MethodInfo TrapDrop = AccessTools.Method(typeof(TrapPressurePlate), "Drop");
    private static readonly AccessTools.FieldRef<TrapPressurePlate, Coroutine?> TrapDropping =
        AccessTools.FieldRefAccess<TrapPressurePlate, Coroutine?>("dropRoutine");
    private static readonly AccessTools.FieldRef<TrapPressurePlate, bool> TrapCanReturn =
        AccessTools.FieldRefAccess<TrapPressurePlate, bool>("canReturn");

    /// <summary>Harmony prefix on TrapPressurePlate.OnInsideStateChanged: whether its drop was idle.</summary>
    public static void TrapInsidePrefix(TrapPressurePlate __instance, out bool __state) =>
        __state = TrapDropping(__instance) == null;

    /// <summary>Harmony postfix on TrapPressurePlate.OnInsideStateChanged: this game's own hero started its drop.</summary>
    public static void TrapInsidePostfix(TrapPressurePlate __instance, bool isInside, bool __state) {
        if (!isInside || !__state || TrapDropping(__instance) == null ||
            GameManager.SilentInstance?.sceneName is not { } scene) return;
        var path = PathOf(__instance.transform);
        Debug.Log($"[BossRule] Plate pressed here: {path} ({scene})");
        Send?.Invoke(scene, Prefix + path);
    }

    /// <summary>Harmony postfix on TempPressurePlate.PreActivate: this game's own hero dropped it.</summary>
    public static void PreActivatePostfix(TempPressurePlate __instance) {
        var echoed = Echoed.Remove(__instance);
        if (GameManager.SilentInstance?.sceneName is not { } scene ||
            !LocalTraps.PlateTells(Down(__instance), echoed)) return;
        var path = PathOf(__instance.transform);
        Debug.Log($"[BossRule] Plate pressed here: {path} ({scene})");
        Send?.Invoke(scene, Prefix + path);
    }

    /// <summary>Another game's plate went down: this game's goes down too, if it is still up and not dropping (its
    /// collider goes off as its drop starts).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Echo(string path) {
        if (Find<TrapPressurePlate>(path) is { } trap) {
            if (TrapDropping(trap) != null || !trap.isActiveAndEnabled) return;
            Debug.Log($"[BossRule] Plate pressed by the room: {path}");
            TrapCanReturn(trap) = true;  // no hero of this game on it: it rises after its delay
            TrapDropping(trap) = trap.StartCoroutine((IEnumerator)TrapDrop.Invoke(trap, null));
            return;
        }

        var plate = Find<TempPressurePlate>(path);
        if (plate == null || Down(plate) || plate.GetComponent<Collider2D>() is { enabled: false }) return;
        Debug.Log($"[BossRule] Plate pressed by the room: {path}");
        Echoed.Add(plate);
        Drop.Invoke(plate, [true]);
    }

    private static T? Find<T>(string path) where T : Component {
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded || s.name == "DontDestroyOnLoad") continue;
            foreach (var root in s.GetRootGameObjects())
            foreach (var p in root.GetComponentsInChildren<T>(true))
                if (PathOf(p.transform) == path) return p;
        }

        return null;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
