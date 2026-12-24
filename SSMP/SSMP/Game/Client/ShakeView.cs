namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.3.21 Task 8) The rule (2026-11-08): what the other player does shakes this screen only while its
/// source shows here; the local player's own doing shakes as in the game alone. GamePatcher applies it to the camera
/// shakes a remote player's hit sets off here (DamageEnemies.ProcessDamageBuffer for a remote attack) and to a remote tink's shake.
/// An enemy's or a boss's hit is no player's doing: it shakes as in the game alone (<see cref="Counts"/>, 0.7).
/// </summary>
internal static class ShakeView {
    /// <summary>The rule's switch; shake_view's twin turns it off with a patch (the shakes as before 0.3.21).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool OnlyInView() => true;

    /// <summary>
    /// Whether a camera shake goes ahead on this screen: always for the local player's own doing; while a remote
    /// player's hit is applied, only when its source shows (the switch off: always, as before).
    /// </summary>
    /// <summary>
    /// (coop, 0.7 looks) Whether a hit counts as the other player's for the rule: only another player's own (its hero's
    /// attacks). An enemy's or a boss's hit shakes as in the game alone, in each game and wherever its target is. Before,
    /// every hit not of this game's hero counted: a boss's hit on a prop off this screen shook neither game (Moorwing's
    /// Charge Sickle Antic on Greymoor_05's sign; prop_hits' red, 2026-12-10_034354-pair3). The switch off: as before.
    /// </summary>
    public static bool Counts(bool notOwnHero, bool otherPlayer, bool onlyPlayers) =>
        onlyPlayers ? otherPlayer : notOwnHero;

    /// <summary>The switch of <see cref="Counts"/>; prop_hits+shake's twin turns it off with a patch.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool OnlyPlayers() => true;

    public static bool Shakes(bool remoteHit, bool sourceShows, bool onlyInView) =>
        !remoteHit || !onlyInView || sourceShows;

    /// <summary>
    /// Whether a tink's shake goes ahead: always for the local player's hit; for a remote player's, while its object
    /// shows (the switch off: never while remote attacks leave the local camera alone, as before).
    /// </summary>
    public static bool TinkShakes(bool local, bool keepsLocalHeroOut, bool tinkShows, bool onlyInView) =>
        local || !keepsLocalHeroOut || (onlyInView && tinkShows);

    /// <summary>How near a struck thing a hero or an enemy must be to count as what struck it (ArrivalByPlayer).</summary>
    public const float ArrivalReach = 8f;

    /// <summary>
    /// (coop, 0.7.1 World; NOTES 3044 and 3125) Whether a struck thing's hits that arrive as a save value (a shell shard
    /// fossil: HolderHits) count as another player's for the rule: always, but with an enemy within ArrivalReach of it
    /// and no other player's hero there. Then the world broke it (Coral_27's Driller charging through two fossils), and
    /// its shake goes ahead as in the game alone: the friend's game left both out, the fossils 34 units off its camera
    /// (2026-12-20_165520-sweep-pair2). No hero beside it is not enough: a Straight Pin breaks one from 15 units, and
    /// its copy here often misses (holder_hits). The switch off (OnlyPlayers): every arrival counts, as before.
    /// shortcut: a player's throw from afar at a thing with an enemy beside it shakes too; send what struck it if noticed
    /// </summary>
    public static bool ArrivalByPlayer(float? nearestOtherHero, float? nearestEnemy, bool onlyPlayers) =>
        !onlyPlayers || nearestOtherHero <= ArrivalReach || !(nearestEnemy <= ArrivalReach);
}
