using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.3.21) Another player's hits on a BreakableHolder (a shell shard fossil), played here as the game's own hit
/// plays them (BreakableHolder.DoHit): each its sound, shake and payout, the last its break. Its shakes keep to the view rule as a remote hit's do (<see cref="RemoteShakes"/>), (0.7.1) unless an enemy broke it
/// (<see cref="ShakeView.ArrivalByPlayer"/>).
/// </summary>
internal static class HolderHits {
    private static readonly AccessTools.FieldRef<BreakableHolder, int> HitsLeft =
        AccessTools.FieldRefAccess<BreakableHolder, int>("hitsLeft");

    private static readonly AccessTools.FieldRef<BreakableHolder, double> LastHitTime =
        AccessTools.FieldRefAccess<BreakableHolder, double>("lastHitTime");

    private static readonly System.Reflection.MethodInfo DoHit = AccessTools.Method(typeof(BreakableHolder), "DoHit",
        new[] { typeof(AttackTypes), typeof(float), typeof(GameObject), typeof(float), typeof(ToolDamageFlags), typeof(bool) });

    public static int Left(BreakableHolder holder) => HitsLeft(holder);

    /// <summary>Its hits down to value, each past its hit cooldown (the doer's hits came apart in time).</summary>
    public static void Play(BreakableHolder holder, int value) {
        // (coop, 0.7.1 World) the view rule only for another player's hit (ShakeView.ArrivalByPlayer)
        Vector2 at = holder.transform.position;
        var hero = Nearest(at, PlayerTargetRegistry.GetTrackedPlayers().Where(player => player != OwnHero()));
        var enemy = Nearest(at, HealthManager.EnumerateActiveEnemies().Where(e => e).Select(e => e.gameObject));
        var byPlayer = ShakeView.ArrivalByPlayer(hero, enemy, ShakeView.OnlyPlayers());
        Logger.Info($"(coop) {holder.name}'s hits arrived, {(byPlayer ? "a player's" : "the world's")}: the nearest other hero {hero:F1} away, enemy {enemy:F1}");
        if (byPlayer) RemoteShakes.Begin();
        try {
            // shortcut: struck from its own place (its debris flies one way), not the hitter's side; send the side if
            // a player ever notices
            for (var hits = HitsLeft(holder) - Mathf.Max(value, 0); hits > 0; hits--) {
                LastHitTime(holder) = 0;
                if (!(bool) DoHit.Invoke(holder, new object[] { AttackTypes.Generic, 0f, holder.gameObject, 1f, ToolDamageFlags.None, false })) break;
            }
        } finally {
            if (byPlayer) RemoteShakes.End();
        }
    }

    private static GameObject? OwnHero() => HeroController.instance != null ? HeroController.instance.gameObject : null;

    /// <summary>The distance to the nearest of these, or null with none.</summary>
    private static float? Nearest(Vector2 at, IEnumerable<GameObject> things) =>
        things.Min(thing => (float?) Vector2.Distance(at, thing.transform.position));
}
