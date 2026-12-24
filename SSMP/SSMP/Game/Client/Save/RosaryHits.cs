using System.Collections;
using HarmonyLib;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.3.21) Another player's hits on a live RosaryCache (a rosary string), owed here when its saved value arrives
/// (<see cref="PersistentApply.ForCache"/>). The copy of their swing hits it as it does the game alone's; the value can
/// come first, and loading it hid the beads with no fling. So the owed hits are played at once as the game's own hit plays
/// them (RosaryCache.Hit: each its fling, sound and shake), and the swing's copy, landing after, is left out
/// (<see cref="PaidHits"/>, 0.7.1; it had a 0.5 s wait before). Its shakes keep to the view rule as a remote
/// hit's do (<see cref="RemoteShakes"/>).
/// </summary>
internal static class RosaryHits {
    /// <summary>The old wait for the copy's swing, for the twin (<see cref="PaidHits.PaysAtOnce"/> skipped).</summary>
    private const float WaitS = 0.5f;

    private static readonly AccessTools.FieldRef<RosaryCache, PersistentIntItem> Persistent =
        AccessTools.FieldRefAccess<RosaryCache, PersistentIntItem>("persistent");

    private static readonly System.Reflection.MethodInfo StateGetter =
        AccessTools.PropertyGetter(typeof(RosaryCache), "State");

    private static readonly System.Reflection.MethodInfo StateCountGetter =
        AccessTools.PropertyGetter(typeof(RosaryCache), "StateCount");

    /// <summary>The scene's RosaryCache that saves itself in item, or null.</summary>
    public static RosaryCache? CacheOf(PersistentIntItem item) {
        foreach (var cache in Object.FindObjectsByType<RosaryCache>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (cache.gameObject.scene == item.gameObject.scene && Persistent(cache) == item) return cache;
        }

        return null;
    }

    /// <summary>Its hits taken so far (State, what its PersistentIntItem saves).</summary>
    public static int State(RosaryCache cache) => (int) StateGetter.Invoke(cache, null);

    /// <summary>Its hits up to value, played next frame unless the copy's swing (or this game's) took them.</summary>
    public static void Owe(RosaryCache cache, int value) => cache.StartCoroutine(Play(cache, value));

    private static IEnumerator Play(RosaryCache cache, int value) {
        yield return PaidHits.PaysAtOnce() ? null : new WaitForSeconds(WaitS);
        RemoteShakes.Begin();
        try {
            // shortcut: struck from its own place (its beads fly one way), not the hitter's side, as HolderHits does
            for (var state = State(cache); state < value; state = State(cache)) {
                var all = PaidHits.IsOneHit(state, value, (int) StateCountGetter.Invoke(cache, null) - 1);
                cache.Hit(new HitInstance {
                    Source = cache.gameObject, AttackType = all ? AttackTypes.Heavy : AttackTypes.Generic,
                    DamageDealt = 1, Multiplier = 1f
                });
                if (State(cache) == state) break;
                if (PaidHits.PaysAtOnce()) PaidHits.Strings.GetOrCreateValue(cache).Paid(Time.unscaledTime);
            }
        } finally {
            RemoteShakes.End();
        }
    }
}
