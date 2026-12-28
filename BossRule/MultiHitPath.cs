namespace BossRule;

/// <summary>
/// How a game names the multi-hitter that caught its hero to the scene host's game, and how that game finds its own:
/// the box's path below its boss with the boss's name as the scene host's game has it (SSMP's copy of the Widow is the
/// root object "Spinner Boss(Clone)", her own ".../Boss Scene/Spinner Boss"). Unity-free, so it is tested without the game.
/// </summary>
internal static class MultiHitPath {
    private const string Clone = "(Clone)";

    /// <summary>Whether that machine on that box is the game's multi-wounder: by its name, but for the Huge Gull's nose
    /// slash (0.7.3), whose machine is named plain FSM.</summary>
    public static bool IsWounder(string fsm, string box) =>
        fsm is "hornet_multi_wounder" or "Multihitter" || fsm == "FSM" && box == "NoseSlash Collider";

    /// <summary>Whether the box at that path is on SSMP's copy of a boss (a root object named "...(Clone)").</summary>
    public static bool IsCopy(string path) {
        var slash = path.IndexOf('/');
        return slash > 0 && path.Substring(0, slash).EndsWith(Clone);
    }

    /// <summary>The copy's box at that path as the scene host's game names its own: the root without "(Clone)".</summary>
    public static string Of(string copyPath) {
        var slash = copyPath.IndexOf('/');
        var root = slash < 0 ? copyPath : copyPath.Substring(0, slash);
        if (root.EndsWith(Clone)) root = root.Substring(0, root.Length - Clone.Length);
        return slash < 0 ? root : root + copyPath.Substring(slash);
    }

    /// <summary>Whether the box at that path is the one named.</summary>
    public static bool Names(string path, string named) => path == named || path.EndsWith("/" + named);

    /// <summary>The message for that player's hero caught by the named box (a box's path has no bar, a name may).</summary>
    public static string Message(string player, string named) => player + "|" + named;

    /// <summary>
    /// (coop, 0.3.23) A catch message with how long the sending game was frozen just before (FrameGaps), in whole
    /// milliseconds after a tab (a box's path and a player's name have none).
    /// </summary>
    public static string Stamp(string message, float frozenS) =>
        message + "\t" + ((int) (frozenS * 1000f + 0.5f)).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>(coop, 0.3.23) A message without its stamp, and the freeze it carries (0 for none).</summary>
    public static (string Message, float FrozenS) Unstamp(string message) {
        var tab = message.LastIndexOf('\t');
        return tab >= 0 && int.TryParse(message.Substring(tab + 1), System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var ms)
            ? (message.Substring(0, tab), ms / 1000f)
            : (message, 0f);
    }

    /// <summary>A message read back, or null if it is none.</summary>
    public static (string Player, string Named)? Read(string message) {
        var bar = message.LastIndexOf('|');
        return bar < 0 ? null : (message.Substring(0, bar), message.Substring(bar + 1));
    }
}
