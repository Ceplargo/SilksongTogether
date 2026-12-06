namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6 enemies A) Whose pool spawns aim at the player nearest the spawner. A Wisp Flame Lantern (Wisp_02, Wisp_07,
/// Wisp_08) spawns a Wisp Fireball whose own FSM chases its game's hero (its Hero variable: FaceObjectV2, DistanceFlyV2,
/// FireAtTarget, ChaseObjectWisp), so each game's fireball dove at its own hero, the explosions 18 to 20 units apart
/// (NOTES 1233). The lantern is now an entity (EntityRegistry.RegistersWispLanterns), the scene host's fireball a followed
/// copy in the other games (ThrownComponent), and the host's fireball chases the player nearest the lantern
/// (GamePatcher.AimSpawnAtNearest). Not the Father of the Flame's (Wisp Pyre Effigy), whose fireballs are the same object.
/// </summary>
internal static class LanternAims {
    /// <summary>Whether what this spawner puts out aims at the player nearest it.</summary>
    public static bool AimsAtNearest(string spawnerName) => spawnerName.StartsWith("Wisp Flame Lantern") && Aims();

    /// <summary>The switch the twin skips (a skipped bool method returns false): the host's fireball chases the host.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Aims() => true;
}
