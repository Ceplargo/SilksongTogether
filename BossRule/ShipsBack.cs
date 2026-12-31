using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3669) A Sea of Sorrow airship that went down comes back in every game. The game makes a crashed ship anew
/// when a fall puts its player back before the ship (HazardRespawnRestore), and each game did so for its own player: the
/// fallen one stood on a ship that the others saw as a wreck. Now the fallen player's game names the ship, and a game in
/// which it has crashed makes its own anew, once its hero is clear of the ship's space. One that still flies there stays.
/// A pirate still alive stays as it is; one killed comes back with the ship (SSMP's CrewRebuild, 0.7.4).
/// </summary>
internal static class ShipsBack {
    public const string Prefix = "Ship back: ";
    private const float LookEvery = 0.25f, Clear = 1f;

    /// <summary>Sends to the room's other players; whether one is there. Set by the client add-on.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? Company;

    private static readonly AccessTools.FieldRef<HazardRespawnRestore, GameObject> Ship =
        AccessTools.FieldRefAccess<HazardRespawnRestore, GameObject>("activeObj");
    private static readonly MethodInfo Remake = AccessTools.Method(typeof(HazardRespawnRestore), "OnPrePositionInstance");

    // the ships to make anew here, once this game's hero is clear of them
    private static readonly List<HazardRespawnRestore> Waiting = [];
    private static bool _told;
    private static float _next;

    /// <summary>The switch ship_back's twin turns off (a skipped bool method returns false): a ship comes back in the
    /// fallen player's game only.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>Harmony postfix of HazardRespawnRestore.OnPrePositionInstance: a ship was made anew here.</summary>
    public static void RemadePostfix(HazardRespawnRestore __instance) {
        if (!__instance.GetComponent<AirshipControl>()) return;
        BrokenProps.LookAgain();  // the new wheel; the twin's too, so it fails for the ship and not for a wheel unlisted
        if (!Shares()) return;
        Waiting.Remove(__instance);
        if (!_told && Company?.Invoke() == true && GameManager.SilentInstance?.sceneName is { } room)
            Send?.Invoke(room, Prefix + PathOf(__instance.transform));
    }

    /// <summary>Another player's game made that ship anew: so does this one, if it went down here.</summary>
    public static void Heard(string room, string path) {
        if (!Shares() || room != GameManager.SilentInstance?.sceneName) return;
        var ship = SceneObjects.Named(path).Select(o => o.GetComponent<HazardRespawnRestore>()).FirstOrDefault(s => s);
        var down = ship && Crashed(ship!);
        if (down && !Waiting.Contains(ship!)) Waiting.Add(ship!);
        Debug.Log($"[BossRule] Ship {path} is back in another game: {(!ship ? "no such ship here" : down ? "back here too, once its space is clear" : "it still flies here")}");
    }

    /// <summary>A wheel is broken in another game that is broken here already: a ship that waits to come back went down
    /// again there, so it stays down.</summary>
    public static void DownAgain(Breakable wheel) => Waiting.RemoveAll(s => s && Ship(s) && wheel.transform.IsChildOf(Ship(s).transform));

    /// <summary>Once per frame while connected: a waiting ship whose space this game's hero has left.</summary>
    public static void Tick() {
        if (Waiting.Count == 0 || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + LookEvery;
        foreach (var ship in Waiting.ToList()) {
            if (!ship || !Crashed(ship)) {  // its room was left, or this game's own fall made it anew
                Waiting.Remove(ship);
            } else if (HeroClear(ship)) {
                _told = true;
                try {
                    Remake.Invoke(ship, null);
                } finally {
                    _told = false;
                    Waiting.Remove(ship);
                }

                Debug.Log($"[BossRule] Ship {PathOf(ship.transform)} made anew here too");
            }
        }
    }

    private static bool Crashed(HazardRespawnRestore ship) =>
        Ship(ship) && Ship(ship).GetComponentsInChildren<Breakable>(true).Any(b => b.IsBroken && PropGives.Crashes(b));

    /// <summary>Whether this game's hero is out of the box around the ship's solid parts, where it comes back.</summary>
    private static bool HeroClear(HazardRespawnRestore ship) {
        if (HeroController.SilentInstance is not { } hero || hero.transform.IsChildOf(Ship(ship).transform)) return false;
        var parts = ship.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger).Select(Presence.ArenaBounds).ToList();
        if (parts.Count == 0) return true;
        var at = hero.GetComponent<Collider2D>().bounds;
        return at.max.x + Clear < parts.Min(b => b.min.x) || at.min.x - Clear > parts.Max(b => b.max.x) ||
               at.max.y + Clear < parts.Min(b => b.min.y) || at.min.y - Clear > parts.Max(b => b.max.y);
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
