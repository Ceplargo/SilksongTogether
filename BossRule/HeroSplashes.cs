using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (0.7.1 sounds B; known-differences row 107) A player's splash into or out of a pool, in every game in the room. The
/// pool reacts to its own game's hero alone (SurfaceWaterRegion.OnTriggerEnter2D wants a HeroController), so a player
/// dropping into the Slab's water was heard and seen splashing on their own screen only. The diver's game sends each
/// splash (HeroSplash), and the other games run the same pool's own splash at that player's copy: its sound, spatter,
/// splash and drips. Not a big splash's camera shake: a player's own shakes stay on their screen (the project,
/// 2026-12-21).
/// </summary>
internal static class HeroSplashes {
    /// <summary>The switch the check's twin skips: a received splash shows nothing.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Copies() => true;

    public static void Apply(Harmony harmony) {
        var me = typeof(HeroSplashes);
        harmony.Patch(AccessTools.Method(typeof(SurfaceWaterRegion), nameof(SurfaceWaterRegion.DoSplashIn),
                [typeof(Transform), typeof(Vector3), typeof(bool), typeof(bool)]),
            postfix: new HarmonyMethod(me, nameof(InPostfix)));
        harmony.Patch(AccessTools.Method(typeof(SurfaceWaterRegion), nameof(SurfaceWaterRegion.DoSplashOut)),
            postfix: new HarmonyMethod(me, nameof(OutPostfix)));
        harmony.Patch(AccessTools.Method(typeof(CameraShakeTarget), nameof(CameraShakeTarget.DoShake)),
            prefix: new HarmonyMethod(me, nameof(ShakePrefix)));
    }

    // The pool whose received splash runs now: its big splash shake is the diver's own. Another shake in that call
    // (none known) still plays.
    private static object? _takingShake;

    private static readonly AccessTools.FieldRef<SurfaceWaterRegion, CameraShakeTarget> BigSplashShake =
        AccessTools.FieldRefAccess<SurfaceWaterRegion, CameraShakeTarget>("bigSplashShake");

    private static bool ShakePrefix(CameraShakeTarget __instance) => !DialogueShare.SplashShakeMuted(__instance, _takingShake);

    private static void InPostfix(SurfaceWaterRegion __instance, Transform obj, Vector3 localPosition, bool isBigSplash, bool playSound) {
        if (playSound) Sent(__instance, obj, isBigSplash ? "big" : "in", localPosition);
    }

    private static void OutPostfix(SurfaceWaterRegion __instance, Transform obj, Vector2 effectsOffset, bool playSound) {
        if (playSound) Sent(__instance, obj, "out", effectsOffset);
    }

    private static void Sent(SurfaceWaterRegion region, Transform obj, string kind, Vector2 at) {
        if (DialogueHooks.Send == null || obj == null || HeroController.SilentInstance is not { } hero || obj != hero.transform) return;
        var scene = GameManager.SilentInstance != null ? GameManager.SilentInstance.sceneName : "";
        Debug.Log($"[BossRule] Hero splash sent: {kind} {PathOf(region.transform)}");
        DialogueHooks.Share(DialogueShare.Encode(new HeroSplash(DialogueHooks.Username?.Invoke() ?? "", scene,
            PathOf(region.transform), kind, at.x, at.y)));
    }

    /// <summary>Another player's splash: the same pool's splash at their copy, when they are in this player's room.</summary>
    public static void Take(HeroSplash splash) {
        if (!Copies() || GameManager.SilentInstance is not { } gm || splash.Scene != gm.sceneName) return;
        var copy = MultiHits.PlayerObject?.Invoke(splash.Player);
        // shortcut: a scene search for the pool, once a splash (a few a dip); a cache if pools ever splash often
        var region = Array.Find(Object.FindObjectsByType<SurfaceWaterRegion>(FindObjectsSortMode.None),
            r => PathOf(r.transform) == splash.Region);
        if (copy != null && region != null) {
            _takingShake = BigSplashShake(region);
            try {
                if (splash.Kind == "out") region.DoSplashOut(copy.transform, new Vector2(splash.X, splash.Y), true);
                else region.DoSplashIn(copy.transform, new Vector3(splash.X, splash.Y), splash.Kind == "big", true);
            } finally {
                _takingShake = null;
            }
        }
        Debug.Log($"[BossRule] Hero splash {(copy != null && region != null ? "shown" : copy == null ? "no copy here" : "no pool here")}: " +
                  $"{splash.Player}'s {splash.Kind} {splash.Region}");
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
