using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.4, print only) One log line for each thing with a HealthManager that wakes and is no shared enemy nor a
/// part of one, with the reason. "on the list, not shared" is one an entry names that was no shared enemy at the look: a
/// pool's or a held spawn at its first wake, or a fault (a copied corpse's Coral Swimmers, NOTES 4133). "an enemy" is one
/// a script made in play: it needs a written entry and its prefab (EntitySpawnRules). One that took the general entry is logged as its room loads: "on the general entry".
/// </summary>
internal static class UnlistedLog {
    /// <summary>The frames an object made in play gets to be registered as an enemy before it is looked at.</summary>
    private const int WaitFrames = 5;

    private static readonly Queue<(HealthManager Health, int Frame)> Woken = new();
    private static readonly HashSet<string> Told = [];
    private static Hook? _hook;

    /// <summary>Hook the wake; a hook that fails (a game update renamed it) is logged.</summary>
    public static void Register() {
        try {
            _hook ??= new Hook(typeof(HealthManager).GetMethod("OnEnable",
                BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)!, OnEnable);
            MonoBehaviourUtil.Instance.OnUpdateEvent += Look;
        } catch (Exception e) {
            Logger.Error($"Could not hook HealthManager.OnEnable, enemies without an entry are not logged:\n{e}");
        }
    }

    /// <summary>Take the hook off.</summary>
    public static void Deregister() {
        _hook?.Dispose();
        _hook = null;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= Look;
        Woken.Clear();
    }

    private static void OnEnable(Action<HealthManager> orig, HealthManager self) {
        orig(self);
        Woken.Enqueue((self, Time.frameCount));
    }

    private static void Look() {
        while (Woken.Count > 0 && Time.frameCount - Woken.Peek().Frame >= WaitFrames) {
            var health = Woken.Dequeue().Health;
            if (health == null || Entity.NumberOf(health.gameObject) >= 0) continue; // shared, also once its original is gone
            var why = EntityRegistry.WhyNotUnlisted(health.gameObject);
            if (why == RegistryPick.Part) continue;
            var listed = EntityRegistry.TryGetEntry(health.gameObject, out _);
            var path = health.name;
            for (var up = health.transform.parent; up != null; up = up.parent) path = up.name + "/" + path;
            var scene = health.gameObject.scene.name;
            if (!Told.Add(scene + "|" + path)) continue;
            var scripts = string.Join("+", health.GetComponents<PlayMakerFSM>().Select(f => f.FsmName));
            Logger.Info($"(coop) health {(listed ? "on the list, not shared" : "without an entry")}: {scene} '{path}', hp {health.hp}, scripts [{scripts}], " +
                        $"{(listed ? "listed" : why ?? "an enemy")}");
        }
    }
}
