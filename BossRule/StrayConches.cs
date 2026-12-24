using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (coop, 0.7 hits, NOTES 1499) The game's own fault, alone as well: a Coral Driller's Shoot that fires while its room
/// unloads (a leave 0.45 to 0.5 s into Shoot Antic) leaves its Conch Projectile live in Extend Bounces at the Shoot
/// Point, never sent its direction, and the global pool keeps it, with its hit box, through every later room. At each
/// scene change, and once more a second after it, every conch this game spawned that is live in Extend Bounces or Init
/// (one that never flew: a shot conch leaves both in its spawn's frame) goes back to its pool.
/// </summary>
internal static class StrayConches {
    private const float RecheckS = 1f;
    private static readonly List<GameObject> Spawned = new();
    private static readonly Dictionary<int, bool> IsConch = new(); // each prefab's name read once, by its id
    private static float _recheckAt = float.MaxValue;

    /// <summary>Whether stuck conches are cleared. Not inlined: stray_conch's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ClearsStrayConches() => true;

    /// <summary>Postfix on <c>ObjectPool.Spawn</c>: each conch the pool hands out (pooled objects come back, so the list
    /// stays the pool's size). A prefab's name is read once; other prefabs' spawns cost a lookup.</summary>
    public static void SpawnPostfix(GameObject prefab, GameObject __result) {
        if (prefab == null || __result == null) return;
        var id = prefab.GetInstanceID();
        if (!IsConch.TryGetValue(id, out var conch)) IsConch[id] = conch = prefab.name.StartsWith("Conch Projectile");
        if (conch && !Spawned.Contains(__result)) Spawned.Add(__result);
    }

    /// <summary>The scene changed: clear now and once more a second later (the shot may come late in the unload).</summary>
    public static void SceneChanged() {
        Clear();
        _recheckAt = Time.unscaledTime + RecheckS;
    }

    /// <summary>Once per frame, from the client add-on.</summary>
    public static void Tick() {
        if (Time.unscaledTime < _recheckAt) return;
        _recheckAt = float.MaxValue;
        Clear();
    }

    private static void Clear() {
        if (!ClearsStrayConches()) return;
        for (var i = Spawned.Count - 1; i >= 0; i--) {
            var conch = Spawned[i];
            if (conch == null) {
                Spawned.RemoveAt(i);
                continue;
            }
            if (!conch.activeInHierarchy) continue;
            var state = Control(conch);
            if (state is not ("Extend Bounces" or "Init")) continue;
            Debug.Log($"[BossRule] A conch stuck in {state} at {conch.transform.position} after a scene change: back to its pool");
            conch.Recycle();
        }
    }

    private static string? Control(GameObject conch) {
        foreach (var fsm in conch.GetComponents<PlayMakerFSM>()) {
            if (fsm.FsmName == "Control") return fsm.ActiveStateName;
        }
        return null;
    }
}
