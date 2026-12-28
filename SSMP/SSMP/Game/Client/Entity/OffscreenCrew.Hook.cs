using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>(coop, 0.7.3) The hook on OffscreenCleanup's look at the camera (OffscreenCrew.cs).</summary>
internal static partial class OffscreenCrew {
    private static readonly FieldInfo Distance =
        typeof(OffscreenCleanup).GetField("offscreenDistance", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static Hook? _hook;

    /// <summary>Hook the look; a hook that fails (a game update renamed it) is logged and the game's rule stays.</summary>
    public static void Register() {
        try {
            _hook ??= new Hook(typeof(OffscreenCleanup).GetMethod(nameof(OffscreenCleanup.BatchedUpdate))!, Look);
        } catch (Exception e) {
            Logger.Error($"Could not hook OffscreenCleanup, an airship's crew goes by one player's camera:\n{e}");
        }
    }

    /// <summary>Take the hook off.</summary>
    public static void Deregister() {
        _hook?.Dispose();
        _hook = null;
    }

    /// <summary>Not inlined: airship_crew's twin skips it, which gives false (the game's rule, by one camera).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsNearOthers() => true;

    private static void Look(Action<OffscreenCleanup> orig, OffscreenCleanup self) {
        if (KeepsNearOthers() && GameCameras.instance.mainCamera is { } camera && camera != null) {
            var reach = (Vector2) Distance.GetValue(self);
            var at = camera.WorldToViewportPoint(self.transform.position);
            // in this player's own reach the game's look goes on: it also notes that the enemy has been on screen
            if (!Near(at.x - 0.5f, at.y - 0.5f, reach.x, reach.y) && PlayerTargetRegistry.RemotePlayers.Any(player => {
                    if (player == null || !player.activeInHierarchy) return false;
                    var there = camera.WorldToViewportPoint(player.transform.position);
                    return Near(at.x - there.x, at.y - there.y, reach.x, reach.y);
                })) return;
        }

        orig(self);
    }
}
