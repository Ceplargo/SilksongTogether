using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7.3) A saltspore (Sea of Sorrow) one player sets off bursts in every game in the room. The game's Saltspore runs in
/// each game by itself: its range counts that game's own hero alone, so the other player saw it stand there unburst
/// (spore_burst). The game where one is set off tells the room which; the others run the same burst from its start, the
/// antic and its sound first, so who stands at it there has the game's own warning. Each game's burst hurts its own hero
/// only. The kill goes in the journal for the game that set it off, not for the told one.
/// </summary>
internal static class SporeFollow {
    public const string Prefix = "Spore:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private sealed class Set {
        public float At;
    }

    private static readonly ConditionalWeakTable<Saltspore, Set> Last = new();
    private static readonly AccessTools.FieldRef<Saltspore, bool> Triggered =
        AccessTools.FieldRefAccess<Saltspore, bool>("isTriggered");
    private static bool _told;

    /// <summary>Harmony prefix on Saltspore.TriggerExplode: whether it waited.</summary>
    public static void TriggerPrefix(Saltspore __instance, out bool __state) => __state = !Triggered(__instance);

    /// <summary>Harmony postfix on Saltspore.TriggerExplode: it was set off, here (by a hero, a hit, an enemy, or the
    /// spore beside it) or by the room's word.</summary>
    public static void TriggerPostfix(Saltspore __instance, bool __state) {
        if (!__state || !Triggered(__instance)) return;
        Last.GetOrCreateValue(__instance).At = Time.time;
        if (_told || GameManager.SilentInstance?.sceneName is not { } scene) return;
        Send?.Invoke(scene, Prefix + PathOf(__instance.transform));
    }

    /// <summary>A spore was set off in another game of this room: this game's too, unless it is the same burst.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Echo(string scene, string path) {
        if (GameManager.SilentInstance?.sceneName != scene || Find(path) is not { isActiveAndEnabled: true } spore) return;
        var since = Last.TryGetValue(spore, out var last) ? Time.time - last.At : float.PositiveInfinity;
        if (!SporeRule.Starts(Triggered(spore), since)) return;
        Triggered(spore) = false;  // growing back here still: its own TriggerExplode stops that and starts anew
        _told = true;
        try {
            spore.TriggerExplode(false, 0f);
        } finally {
            _told = false;
        }
    }

    private static Saltspore? Find(string path) {
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded || s.name == "DontDestroyOnLoad") continue;
            foreach (var root in s.GetRootGameObjects())
            foreach (var spore in root.GetComponentsInChildren<Saltspore>())
                if (PathOf(spore.transform) == path) return spore;
        }

        return null;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
