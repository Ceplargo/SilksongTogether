using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7 sounds A, NOTES 1723) A dock pipe trapdoor (the game's Trapdoor; Room_Forge, Bone_East_12, Dock_03, Dock_03c,
/// Dock_03d) has no saved value: a lever's hit opens it in the striking player's game (InternalOpenDoor, from OpenDoor or
/// OpenDoorCustomSilent), and it closes about 1.5 s later; the other player saw it stay shut (probe_trapdoor, NOTES
/// 566). The game where it opened tells the room; every other game there opens its own the same way (its animation,
/// sound and close clock, kept open while its own hero is under it, as in the game alone).
/// </summary>
internal static class TrapdoorFollow {
    public const string Prefix = "Trapdoor:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private static bool _echoing;
    private static readonly MethodInfo Open = AccessTools.Method(typeof(Trapdoor), "InternalOpenDoor");
    private static readonly AccessTools.FieldRef<Trapdoor, PersistentBoolItem> Saved =
        AccessTools.FieldRefAccess<Trapdoor, PersistentBoolItem>("persistent");

    /// <summary>Harmony postfix on Trapdoor.InternalOpenDoor (private: OpenDoor is small enough to be inlined into its
    /// callers): this game's own opening.</summary>
    public static void OpenPostfix(Trapdoor __instance, int direction, bool skip) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene == null || !TrapdoorWords.Tells(_echoing, (bool) Saved(__instance))) return;
        var path = PathOf(__instance.transform);
        Debug.Log($"[BossRule] Trapdoor opened here: {path} ({scene})");
        Send?.Invoke(scene, Prefix + TrapdoorWords.Word(path, direction, skip));
    }

    /// <summary>Another game's trapdoor opened: this game's opens the same way.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // trapdoor_follow's twin skips it
    public static void Echo(string word) {
        if (TrapdoorWords.Parse(word) is not { } w) return;
        var door = Find(w.Path);
        if (door == null || !door.isActiveAndEnabled) return;
        // (0.7.4) an arena's hatch, shut for the fight on here: the word is a player's who came into the room just now
        if (door.GetComponentInParent<BattleScene>() is { } arena && StartGate.BattleStarted(arena) &&
            !StartGate.BattleCompleted(arena) && LeavesFightsShut()) {
            Debug.Log($"[BossRule] Trapdoor left shut, its fight is on: {w.Path}");
            return;
        }

        Debug.Log($"[BossRule] Trapdoor opened by the room: {w.Path}");
        _echoing = true;
        try {
            Open.Invoke(door, [w.Direction, w.Skip]);
        } finally {
            _echoing = false;
        }
    }

    /// <summary>
    /// Whether the hatch of an arena whose fight is on stays shut on another game's word; its own script opens it as the
    /// fight ends. Not inlined: arena_hatch's twin skips it, and Arborium_07's hatch opens in the host's fight.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool LeavesFightsShut() => true;

    private static Trapdoor? Find(string path) {
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded || s.name == "DontDestroyOnLoad") continue;
            foreach (var root in s.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Trapdoor>(true))
                if (PathOf(t.transform) == path) return t;
        }

        return null;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
