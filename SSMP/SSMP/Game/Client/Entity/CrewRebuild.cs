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
/// player's way on; the crew is every player's, so a pirate still out stays as it is.
/// (0.7.4) One that died comes back with the ship, as in the game alone: the game that runs the room makes it, under the
/// number of the dead one, and the others are told (EntityComponentType.Anew). A fall in another player's game asks for it.
/// </summary>
internal static class CrewRebuild {
    // each ship's crew now, in the order of its template; one that died can be a destroyed object
    private static readonly ConditionalWeakTable<HazardRespawnRestore, GameObject[]> Crews = new();

    private static EntityManager? _manager;
    private static Hook? _hook;
    private static Hook? _fallHook;

    /// <summary>Hook the rebuild; a hook that fails (a game update renamed it) is logged and the game's rebuild stays.</summary>
    public static void Register(EntityManager manager) {
        _manager = manager;
        try {
            _hook ??= new Hook(typeof(HazardRespawnRestore)
                .GetMethod("OnPrePositionInstance", BindingFlags.NonPublic | BindingFlags.Instance)!, Rebuild);
            _fallHook ??= new Hook(typeof(HazardRespawnRestore)
                .GetMethod("OnPrePosition", BindingFlags.Public | BindingFlags.Static)!, Falls);
        } catch (Exception e) {
            Logger.Error($"Could not hook HazardRespawnRestore, a fall remakes an airship's crew in one game:\n{e}");
        }
    }

    /// <summary>Take the hook off.</summary>
    public static void Deregister() {
        _hook?.Dispose();
        _hook = null;
        _fallHook?.Dispose();
        _fallHook = null;
    }

    /// <summary>Not inlined: airship_crew's twin skips it, which gives false (the crew made anew in one game).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsCrew() => true;

    /// <summary>Not inlined: airship_crew+back skips it, which gives false (a killed pirate stays dead, as in 0.7.3).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool BringsBack() => true;

    /// <summary>Not inlined: loose_pieces+crew skips it, which gives false (a new pirate drops what the dead one threw).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsThrown() => true;

    /// <summary>The room's enemies are registered: each new ship's crew is noted, and a copy that dies arms its ship's
    /// restore as its original would (the game's own arming is by the enemy's death in that game).</summary>
    public static void Learn() {
        foreach (var ship in HazardRespawnRestore._restoreGroups ?? []) {
            if (!ship.activeObj || Crews.TryGetValue(ship, out _)) continue;
            var crew = Enemies(ship.activeObj);
            Crews.Add(ship, crew);
            foreach (var enemy in crew) Arms(ship, enemy);
        }
    }

    private static void Arms(HazardRespawnRestore ship, GameObject enemy) {
        if (BringsBack() && Entity.CopyOf(enemy) is { } copy && copy.TryGetComponent<HealthManager>(out var health))
            health.RegisterHazardRespawnRestore(ship);
    }

    private static GameObject[] Enemies(GameObject ship) =>
        ship.GetComponentsInChildren<HealthManager>(true).Select(h => h.gameObject).ToArray();

    /// <summary>A template's pirates are entities too, switched off while another game runs the room: a new one made from
    /// it would never come on.</summary>
    private static void AsPlaced(GameObject template) {
        if (BringsBack() && _manager?.EntityOf(template) is { } entity) template.SetActive(entity.StartsOn);
    }

    // health 0: a player who came in after its death is told no more of it than that
    private static bool Dead(GameObject? enemy) =>
        enemy == null || enemy.GetComponent<HealthManager>() is var health && (health.isDead || health.hp <= 0);

    /// <summary>A hero is put back after a fall. The game remakes only a ship that was hit in this game, so one whose pirate
    /// died before this player came in is let through too.</summary>
    private static void Falls(Action<Vector2> orig, Vector2 back) {
        if (BringsBack() && _manager is { SceneRoleDetermined: true } manager) {
            foreach (var ship in HazardRespawnRestore._restoreGroups ?? []) {
                if (Crews.TryGetValue(ship, out var crew) && crew.Any(o => manager.EntityOf(o) is { } pirate &&
                        Dead(manager.IsSceneHost ? pirate.Object.Host : pirate.Object.Client))) ship.EnableRestore();
            }
        }

        orig(back);
    }

    private static void Rebuild(Action<HazardRespawnRestore> orig, HazardRespawnRestore self) {
        if (!KeepsCrew()) {
            orig(self);
            return;
        }

        var kept = self.manualDestroy?.Where(o => o != null && Entity.CopyOf(o) != null).ToList() ?? [];
        foreach (var enemy in kept) {
            self.manualDestroy!.Remove(enemy);
            if (enemy.transform.parent != null) enemy.transform.SetParent(null, true); // still aboard: not gone with the ship
        }

        foreach (var template in Enemies(self.gameObject)) AsPlaced(template);
        orig(self);
        var made = Enemies(self.activeObj);
        var crew = BringsBack() && _manager is { SceneRoleDetermined: true } && Crews.TryGetValue(self, out var known) &&
                   known.Length == made.Length ? known : null;
        int back = 0, asked = 0, left = 0;
        for (var i = 0; i < made.Length; i++) {
            if (crew != null && _manager!.EntityOf(crew[i]) is { } old) {
                if (_manager.IsSceneHost && (crew[i] == null || !crew[i].activeInHierarchy)) {
                    crew[i] = made[i];
                    _manager.Renew(old, made[i]);
                    Arms(self, made[i]);
                    back++;
                    continue;
                }

                if (!_manager.IsSceneHost && Dead(old.Object.Client)) {
                    old.SendsAnew(false);
                    asked++;
                }
            }

            if (!EntityRegistry.TryGetEntry(made[i], out _)) continue;
            // under a switched-off object, not destroyed: the ship's ActivateObjectDelay switches its pirate on later, and
            // threw at every frame on a destroyed one
            var off = new GameObject("Crew Left Out");
            off.SetActive(false);
            off.transform.SetParent(made[i].transform.parent, false);
            made[i].transform.SetParent(off.transform, true);
            left++;
        }

        Logger.Info($"(coop) {self.name} made anew by a fall: {kept.Count} of its crew kept, {back} back, {asked} asked for, " +
                    $"{left} new ones left out");
    }

    /// <summary>Scene host: another player fell, and in that game the ship came back without this pirate, dead there. On a
    /// ship that went down here too it comes with the ship (BossRule's ShipsBack makes it anew).</summary>
    public static void Asked(Entity pirate) {
        if (!BringsBack() || Find(pirate) is not var (ship, i) || !Dead(Crews.TryGetValue(ship, out var crew) ? crew[i] : null)) return;
        if (!ship.activeObj || ship.activeObj.TryGetComponent<AirshipControl>(out var control) && control.animator &&
            control.animator.enabled) {
            Logger.Info($"(coop) {ship.name} is down: its pirate comes back with it");
            return;
        }

        Renews(pirate, ship, i);
    }

    /// <summary>Another game: the scene host's pirate is a new one.</summary>
    public static void Follow(Entity pirate) {
        if (Find(pirate) is var (ship, i)) Renews(pirate, ship, i);
        else Logger.Warn($"(coop) entity {pirate.Id} ({pirate.Type}) is new in the scene host's game, and no ship here had it");
    }

    private static (HazardRespawnRestore, int)? Find(Entity pirate) {
        foreach (var ship in HazardRespawnRestore._restoreGroups ?? []) {
            if (Crews.TryGetValue(ship, out var crew) &&
                Array.FindIndex(crew, o => ReferenceEquals(o, pirate.Object.Host)) is var i and >= 0) return (ship, i);
        }

        return null;
    }

    /// <summary>A new pirate from the ship's template, at its place on the ship that is here now.</summary>
    private static void Renews(Entity pirate, HazardRespawnRestore ship, int i) {
        Crews.TryGetValue(ship, out var crew);
        var template = Enemies(ship.gameObject)[i];
        AsPlaced(template);
        var place = ship.activeObj ? Below(ship.activeObj.transform, ship.transform, template.transform.parent) : null;
        var made = UnityEngine.Object.Instantiate(template, place, false);
        made.name = template.name;
        foreach (var caller in made.GetComponentsInChildren<IHazardRespawnRestoreCaller>(true)) caller.RegisterHazardRespawnRestore(ship);
        ship.manualDestroy?.Add(made);
        if (place != null) {
            foreach (var delay in ship.activeObj.GetComponentsInChildren<ActivateObjectDelay>(true)) {
                if (!ReferenceEquals(delay.objectToActivate, crew![i])) continue;
                delay.objectToActivate = made;
                made.SetActive(true);
            }
        }

        crew![i] = made;
        _manager!.Renew(pirate, made);
        Arms(ship, made);
        Logger.Info($"(coop) {ship.name}: {made.name} is back, number {pirate.Id}");
    }

    /// <summary>The object of the live ship at the template's place of this one, by names; null when it isn't there.</summary>
    private static Transform? Below(Transform live, Transform template, Transform of) =>
        of == template ? live : Below(live, template, of.parent) is { } parent && parent ? parent.Find(of.name) : null;
}
