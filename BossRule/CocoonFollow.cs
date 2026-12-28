using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7.3) A Health Cocoon stirs, with a sound, after a wait its game draws anew each time (2 to 6 s), so it stirred at
/// other moments on the two screens (cocoon_moves). The room's scene host draws the wait and tells the room; the other
/// games' cocoon stirs on that word. A game that becomes the scene host goes on with its own wait.
/// </summary>
internal static class CocoonFollow {
    public const string Prefix = "Cocoon:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game follows another's room; set by the client add-on.</summary>
    public static Func<bool>? NotSceneHost;

    private static readonly HashSet<HealthCocoon> Told = [];

    /// <summary>The switch cocoon_moves' twin skips (a skipped bool method returns false): each game draws its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    /// <summary>Harmony postfix on HealthCocoon.Animate: the same loop, its wait the room's.</summary>
    public static void AnimatePostfix(HealthCocoon __instance, ref IEnumerator __result) => __result = Stir(__instance);

    private static IEnumerator Stir(HealthCocoon cocoon) {
        while (true) {
            var at = Time.time + UnityEngine.Random.Range(cocoon.waitMin, cocoon.waitMax);
            while (!Told.Remove(cocoon) && (Time.time < at || Follows() && NotSceneHost?.Invoke() == true)) yield return null;
            if (NotSceneHost?.Invoke() == false && GameManager.SilentInstance?.sceneName is { } scene)
                Send?.Invoke(scene, Prefix + PathOf(cocoon.transform));
            cocoon.PlaySound(cocoon.moveSound);
            if (!cocoon.animator) continue;
            var clip = cocoon.animator.GetClipByName(cocoon.sweatAnimation);
            cocoon.animator.Play(clip);
            yield return new WaitForSeconds(clip.frames.Length / clip.fps);
            cocoon.animator.Play(cocoon.idleAnimation);
        }
    }

    /// <summary>The scene host's cocoon stirs: this game's too.</summary>
    public static void Echo(string scene, string path) {
        if (!Follows() || GameManager.SilentInstance?.sceneName != scene) return;
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded || s.name == "DontDestroyOnLoad") continue;
            foreach (var root in s.GetRootGameObjects())
            foreach (var cocoon in root.GetComponentsInChildren<HealthCocoon>())
                if (!cocoon.activated && PathOf(cocoon.transform) == path) {
                    Told.Add(cocoon);
                    return;
                }
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
