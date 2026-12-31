namespace SSMP.Game.Server;

/// <summary>
/// When the host's game saves itself while friends play: friends' progress reached disk only when the host's game
/// saved (a bench), so a crash lost theirs too (upstream review #5). The host's game saves with the game's own save,
/// as quitting does, and that writes the friends' save data in the same moment, so after a crash the world and
/// everyone's things come back in step. Kept free of Unity types so it can be tested without the game.
/// </summary>
internal static class CoopAutoSave {
    /// <summary>
    /// Seconds between saves while friends are in (checks set it shorter).
    /// </summary>
    public static float IntervalSeconds = 180;

    /// <summary>
    /// Whether the host's game should save now.
    /// </summary>
    /// <param name="now">The time in seconds.</param>
    /// <param name="lastSave">When the host's game last saved (any save: a bench too).</param>
    /// <param name="friends">How many other players are in.</param>
    /// <param name="friendLeft">Whether a friend left since the last save.</param>
    /// <param name="inControl">Whether the host's hero is in the game and under the player's control: not dead,
    /// watching a fight, in a cutscene or between rooms; or at rest (<see cref="AtRest"/>).</param>
    public static bool Due(double now, double lastSave, int friends, bool friendLeft, bool inControl) =>
        inControl && (friendLeft || friends > 0 && now - lastSave >= IntervalSeconds);

    /// <summary>
    /// (coop, 0.7.4) Whether the host's game may save while its player rests at a bench or has the pause menu open: both
    /// keep the hero out of control for as long as the player likes, and a crash then cost everyone all of it. A pause
    /// alone does not do when something else has the hero (a talk, a lever, a fight watched). Not with the inventory
    /// open: the game writes its save in the background from the live values, and a locket spent meanwhile could be
    /// saved without its slot.
    /// </summary>
    /// <param name="allowed">Whether the game would save at a quit now (OwnSave.Allowed).</param>
    /// <param name="atBench">PlayerData.atBench.</param>
    /// <param name="paused">Whether the pause menu is open.</param>
    /// <param name="relinquished">HeroController.controlReqlinquished.</param>
    /// <param name="inventoryOpen">PlayerData.isInventoryOpen.</param>
    public static bool AtRest(bool allowed, bool atBench, bool paused, bool relinquished, bool inventoryOpen) =>
        allowed && !inventoryOpen && (atBench || paused && !relinquished);

    /// <summary>
    /// (coop, 0.7) Whether the host's Quit to Menu writes the friends' save data before its server stops. SSMP stops
    /// the server at the start of the quit, before the game's quit save, and the save hook writes nothing with no server,
    /// so the friends' changes since the last save were lost (NOTES 2720). Not when the game's quit will not save (its
    /// own test in UIManager.ReturnToMainMenu): the friends' data would then run ahead of the world.
    /// </summary>
    /// <param name="started">Whether the host's server runs.</param>
    /// <param name="fullSync">Whether the server keeps save data (full synchronisation).</param>
    /// <param name="disablePause">PlayerData.disablePause.</param>
    /// <param name="disableSaveQuit">PlayerData.disableSaveQuit.</param>
    public static bool WritesAtQuit(bool started, bool fullSync, bool disablePause, bool disableSaveQuit) =>
        started && fullSync && !disablePause && !disableSaveQuit;
}
