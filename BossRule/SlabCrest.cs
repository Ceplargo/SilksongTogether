namespace BossRule;

/// <summary>
/// (0.5.1 World A Task 5) Slab_16's cloakless fight in co-op: the decisions SlabCrests acts on. Unity-free, so it is
/// tested without the game.
/// </summary>
internal static class SlabCrest {
    /// <summary>The crest a Slab capture equips (HeroSlabCapture.ApplyCaptured: Gameplay.CloaklessCrest).</summary>
    public const string Cloakless = "Cloakless";

    /// <summary>
    /// Whether this game gives its hero the crest and stored rosaries back now: the cloakless fight is won
    /// (slab_cloak_battle_completed, shared) and its hero still wears the Cloakless crest. Only the game that ran the
    /// fight's intro gave them back (its Attack End); the game's own repair, FixUpSaveState, gives the crest back at
    /// the next save and the stored rosaries never.
    /// </summary>
    public static bool Repairs(bool won, string? crest) => won && crest == Cloakless;

    /// <summary>Event Control's two fight states (Battle Scene's BoolTest on the crest picks one).</summary>
    public const string CloakedFight = "Battle Cloaked", CloaklessFight = "Battle Cloakless";

    /// <summary>
    /// (ruling 2) The fight a game that does not run Slab_16 takes: the scene host's, when this game's Event Control is
    /// in the other fight state; else null. Each game picked by its own crest, so a player not captured met the cloaked
    /// fight while the captured one fought the cloakless one in the same room (probe_jailer_capture's away case, then
    /// Slab_16: local/t5_fight_red_p3_01.log).
    /// </summary>
    public static string? FightToTake(string? own, string? host) => own != host && (own == CloakedFight || own == CloaklessFight) &&
        (host == CloakedFight || host == CloaklessFight) ? host : null;

    /// <summary>
    /// Whether a game loading Slab_16 puts the Cloakless crest back first: the fight not won, its hero's crest given
    /// back by the intro (PreviousCrestID Cloakless) and not Cloakless now. The game alone saves that state so at any
    /// save in the room (PlayerData.OnBeforeSave), so a re-entry meets the cloakless fight again; in co-op the crest is
    /// a player's own value the server keeps, which a quit's save never reaches, so a player who quit mid-fight came
    /// back to the cloaked fight, not started, while the other fought on (the world sweep's "lead rejoins").
    /// </summary>
    public static bool SwapsAtEntry(bool won, string? crest, string? previous) => !won && crest != Cloakless && previous == Cloakless;
}
