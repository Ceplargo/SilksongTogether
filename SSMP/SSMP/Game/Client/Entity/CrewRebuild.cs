using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3; NOTES 3613) When a player's fall puts it back before an airship, the game's HazardRespawnRestore destroys
/// the ship and its crew and makes both anew, in that player's game alone: the host then fought a pirate at full health
/// that no other game had, and its real one was gone from theirs. The ship still comes back, as it may be the fallen
/// player's way on; the crew is every player's, so those out stay as they are and the new ship comes without any.
/// </summary>
internal static class CrewRebuild {
    private static readonly FieldInfo MadeEnemies =
        typeof(HazardRespawnRestore).GetField("manualDestroy", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static Hook? _hook;

    /// <summary>Hook the rebuild; a hook that fails (a game update renamed it) is logged and the game's rebuild stays.</summary>
    public static void Register() {
        try {
            _hook ??= new Hook(typeof(HazardRespawnRestore)
                .GetMethod("OnPrePositionInstance", BindingFlags.NonPublic | BindingFlags.Instance)!, Rebuild);
        } catch (Exception e) {
            Logger.Error($"Could not hook HazardRespawnRestore, a fall remakes an airship's crew in one game:\n{e}");
        }
    }

    /// <summary>Take the hook off.</summary>
    public static void Deregister() {
        _hook?.Dispose();
        _hook = null;
    }

    /// <summary>Not inlined: airship_crew's twin skips it, which gives false (the crew made anew in one game).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsCrew() => true;

    private static void Rebuild(Action<HazardRespawnRestore> orig, HazardRespawnRestore self) {
        if (!KeepsCrew()) {
            orig(self);
            return;
        }

        var old = (List<GameObject>?) MadeEnemies.GetValue(self);
        var kept = old?.Where(o => o != null && Entity.CopyOf(o) != null).ToList() ?? [];
        foreach (var enemy in kept) {
            old!.Remove(enemy);
            if (enemy.transform.parent != null) enemy.transform.SetParent(null, true); // still aboard: not gone with the ship
        }

        orig(self);
        var made = ((List<GameObject>) MadeEnemies.GetValue(self))
            .Where(o => o.GetComponent<HealthManager>() != null && EntityRegistry.TryGetEntry(o, out _)).ToList();
        foreach (var enemy in made) {
            // under a switched-off object, not destroyed: the ship's ActivateObjectDelay switches its pirate on later, and
            // threw at every frame on a destroyed one
            var off = new GameObject("Crew Left Out");
            off.SetActive(false);
            off.transform.SetParent(enemy.transform.parent, false);
            enemy.transform.SetParent(off.transform, true);
        }

        Logger.Info($"(coop) {self.name} made anew by a fall: {kept.Count} of its crew kept, {made.Count} new ones left out");
    }
}
