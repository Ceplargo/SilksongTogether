using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop) The objects this game's FSMs spawned from the global pool as plain objects (not entities: the other games
/// replay the spawn), by instance id (a pooled object keeps its id each time it is reused). An action on one is sent,
/// though the entity registry matches it by name and FSM: the Last Judge's stomp wave holds "Last Judge" in its name
/// and an FSM named Control, so its SetScale was taken for another entity's own and never sent, and the friend's
/// right-going wave ran unturned (bosses Task 14, NOTES 326).
/// </summary>
internal static class PlainSpawns {
    private static readonly Spawned Objects = new();

    internal sealed class Spawned {
        private readonly HashSet<int> _ids = [];
        public void Add(int id) => _ids.Add(id);
        public bool Has(int id) => _ids.Contains(id);
    }

    /// <summary>An object spawned from the pool as a plain object (EntityFsmActions' SpawnObjectFromGlobalPool).</summary>
    public static void Add(int instanceId) => Objects.Add(instanceId);

    /// <summary>Whether an object the registry matched (or not) is another entity, whose actions it sends itself.</summary>
    public static bool IsEntity(int instanceId, bool registryMatch) => IsEntity(registryMatch, Objects.Has(instanceId));

    internal static bool IsEntity(bool registryMatch, bool plainSpawn) => registryMatch && !(Counts() && plainSpawn);

    /// <summary>A plain spawn is not another entity. Not inlined: stomp_wave's twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Counts() => true;

    /// <summary>
    /// (0.5) Whether a fling's object the registry matched is sent whole (an EntitySpawn), so the fling itself is not
    /// sent: only one the other games can build. A projectile whose name holds its thrower's matched the thrower's entry
    /// ("Lightbearer Globe Projectile", "Swamp Muckman Dart", "Song Reed Pin Projectile"): its fling's random values were
    /// not kept nor the fling sent, and as an entity the other games could not build it, so they had none (Library_04).
    /// </summary>
    internal static bool FlingSentWhole(bool registryMatch, bool othersBuild) =>
        registryMatch && (othersBuild || !FlingsLookAlikes());

    /// <summary>(0.7.4) Whether the other games build a flung object of this name: its entry's type is one they can, and it is
    /// that enemy itself. The Lightbearer is, for the Scrollkeeper's buddy, and its globe matched it: neither the globe nor its
    /// fling was sent, unseen while FlungThrows' table made the other games' globes.</summary>
    internal static bool OthersBuild(EntityType type, string name, bool canSpawn) =>
        canSpawn && EntitySpawnRules.SpawnsObject(type, name.EndsWith("(Clone)") ? name : name + "(Clone)", letOut: true);

    /// <summary>The fix's switch. Not inlined: the enemy sweep's twin skips it (Library_04's Lightbearer).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FlingsLookAlikes() => true;
}
