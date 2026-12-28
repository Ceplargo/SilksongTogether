namespace SSMP.Game.Client.Save;

/// <summary>
/// (coop, 0.7.3) Bay_Fort_06's crane lowers its platform for 14 s in every game in the room once one player hits its lever.
/// The lever's DROP START switches the waiting crane's FSM on, which starts it over: its first state puts the platform
/// away at once when Bay_Fort_06_shortcut_progress is above 0. In the game alone that value is 0 until the drop itself
/// sets it to 1; the other player's 1 can come just before this game's own drop (2 of 4 sweeps, probe_crane), and the
/// platform went from under whoever stood on it. So the waiting crane reads 0 as it is switched on.
/// </summary>
internal static class CraneDrop {
    /// <summary>The event that switches the crane on.</summary>
    public const string DropEvent = "DROP START";
    private const string Room = "Bay_Fort_06";
    /// <summary>The saved value its first state reads.</summary>
    public const string Progress = "Bay_Fort_06_shortcut_progress";

    /// <summary>Whether a crane that gets this event would skip its drop: it still waits, the saved drop is there.</summary>
    /// <param name="platformOut">Whether its platform is still out: a dropped crane's is switched off.</param>
    public static bool Skips(string? word, string room, bool platformOut, float progress) =>
        word == DropEvent && room == Room && platformOut && progress > 0f;
}
