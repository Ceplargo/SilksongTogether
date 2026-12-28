using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3) A wind clam's air (Bay_Island_Clam) in a game that does not run the room: the copy's own air, on and off
/// with the state of the runner's clam. The clam's script finds its Updraft Region in Init, sets it free and sends it its
/// events. A copy's Init runs twice: SSMP's own run of it, and PlayMaker's, which starts a script that never ran as it is
/// switched off. The second found no region (it was free by then) and emptied the variable, so the events went to the
/// region under the switched-off original and no air blew (NOTES 3771, 3710). By the state, not the events, so a player who
/// comes in while a clam is open finds its air too. Unity-free, so it is tested without the game.
/// </summary>
internal static class ClamWind {
    /// <summary>The clam script's variable that holds its air, and the script on it.</summary>
    public const string Variable = "Updraft", Script = "Control";

    public static bool Has(EntityType type) => type is EntityType.ClamAir or EntityType.ClamGround;

    /// <summary>Whether a clam in this state blows, or null when the state says nothing (Open comes from a shut clam and,
    /// struck again, from a blowing one).</summary>
    public static bool? Blows(string? clam) => clam switch {
        "Start Updraft" or "Opened" or "Close Wait" or "Sing" => true,
        "Closed" or "Closed Air" or "Close" or "Dead" or "Swallow Object" or "Die" => false,
        _ => null
    };

    /// <summary>The event the air of a clam in this state is due, by the air script's own state, or null for none. One that
    /// never started is started by the event.</summary>
    public static string? Tell(string? clam, string? air) => (Blows(clam), air) switch {
        (true, null or "" or "Init" or "Inactive") => "ACTIVATE QUICK",
        (false, not (null or "" or "Init" or "Inactive" or "Force Exit" or "Deactivate")) => "DEACTIVATE",
        _ => null
    };

    /// <summary>Not inlined: clam_wind's twin skips it, which gives false (no air, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
