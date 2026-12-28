using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3863) An airship that flies to and fro (AirshipControl.MoveRoutine) is in the same place in every game. Each
/// game counted its time from its own load and stopped it while the ship was off its own screen: up to 5.6 units apart. In a
/// session a ship flies on, and its time is the room's: the scene host's game says when each began (ClockFollow's words). A
/// ship that is off, or stood still while this game's hero climbed onto it, gets there a little faster or slower
/// (OwnClocks.ShipStep), so it never jumps under a player.
/// </summary>
internal static class ShipClocks {
    public const string State = "ship";
    private const float NearX = 40f, NearY = 25f;  // more than a screen: nobody sees or stands on a ship that far
    private const float NewS = 1.5f;  // a ship just made (the room loads, or a crashed one is back) goes there at once

    private static readonly AccessTools.FieldRef<AirshipControl, bool> Climbing = AccessTools.FieldRefAccess<AirshipControl, bool>("isMovementPaused");
    private static readonly AccessTools.FieldRef<AirshipControl, bool> OffScreen = AccessTools.FieldRefAccess<AirshipControl, bool>("isForcedPaused");
    private static readonly AccessTools.FieldRef<AirshipControl, Vector2> Way = AccessTools.FieldRefAccess<AirshipControl, Vector2>("movementTarget");
    private static readonly AccessTools.FieldRef<AirshipControl, AnimationCurve> Curve = AccessTools.FieldRefAccess<AirshipControl, AnimationCurve>("moveCurve");
    private static readonly AccessTools.FieldRef<AirshipControl, float> Loop = AccessTools.FieldRefAccess<AirshipControl, float>("moveDuration");

    // when each ship's time began, on this game's clock
    private static readonly Dictionary<(string Scene, string Path), float> Began = new();
    private static int _found;

    /// <summary>Whether ships fly on the room's time. Not inlined: ships_fly's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    public static int Count => Began.Count;

    /// <summary>The ships found since the last call.</summary>
    public static int Found() {
        var found = _found;
        _found = 0;
        return found;
    }

    /// <summary>Another room: its own ships can have begun already.</summary>
    public static void Entered(string? scene) {
        foreach (var key in Began.Keys.Where(k => k.Scene != scene).ToList()) Began.Remove(key);
    }

    public static IEnumerable<(string Path, float Time)> Now(string scene) =>
        Began.Where(b => b.Key.Scene == scene).Select(b => (b.Key.Path, Time.unscaledTime - b.Value));

    /// <summary>The scene host's word of a ship's time.</summary>
    public static void Take(string scene, string path, float time) => Began[(scene, path)] = Time.unscaledTime - time;

    /// <summary>AirshipControl.MoveRoutine prefix.</summary>
    public static bool MovePrefix(AirshipControl __instance, ref IEnumerator __result) {
        __result = Fly(__instance);
        return false;
    }

    /// <summary>The game's own routine, its time the room's in a session.</summary>
    private static IEnumerator Fly(AirshipControl ship) {
        var from = (Vector2) ship.transform.position;
        var to = from + Way(ship);
        var key = (ship.gameObject.scene.name, ClockFollow.PathOf(ship.transform));
        var made = Time.time;
        var shown = 0f;
        var wait = new WaitForFixedUpdate();
        while (true) {
            var follows = ClockFollow.Connected?.Invoke() == true && Follows();
            if (follows && !Began.ContainsKey(key)) {
                Began[key] = Time.unscaledTime - shown;
                _found++;
                ClockFollow.TellShip(key.Item2, shown);
            }

            if (Climbing(ship) || !follows && OffScreen(ship)) {
                yield return wait;
                continue;
            }

            ship.transform.SetPosition2D(Vector2.Lerp(from, to, Curve(ship).Evaluate(shown / Loop(ship))));
            yield return wait;
            shown += follows && Began.TryGetValue(key, out var began)
                ? OwnClocks.ShipStep(Time.unscaledTime - began, shown, Loop(ship), Time.fixedDeltaTime, Jumps(ship, made))
                : Time.fixedDeltaTime;
        }
    }

    private static bool Jumps(AirshipControl ship, float made) {
        if (HeroController.SilentInstance is not { } hero) return true;
        var off = hero.transform.position - ship.transform.position;
        return !hero.transform.IsChildOf(ship.transform)
               && (Time.time - made < NewS || OffScreen(ship) && (Mathf.Abs(off.x) > NearX || Mathf.Abs(off.y) > NearY));
    }
}
