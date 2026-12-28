using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (0.7.1 hits, K7) A copy takes a sent clip at once but eases to a sent place over 0.05 to 0.2 s. A Blade Spider that
/// drops from the ceiling opens its slash box with its landing clip, so the copy slashed up to 3 units above the floor
/// (Library_09, Library_12). Its copy is put at the last place sent as that clip comes.
/// The Cogwork Dancers land and catch each other the same way, put there by an action: their copy stood there for one
/// frame, went back up to 4 units and slid down again (NOTES 3025).
/// (0.7.3) The Bay Pirate Hookshot dives at 45 units a second and opens its slash box as it lands: the copy's box was up
/// to 1.6 units above the floor (Bay_Ship_03). No other enemy's landing changes.
/// </summary>
internal static class CopyLandings {
    /// <summary>Whether a copy of this type in this room goes to its last sent place at once as this clip starts.</summary>
    public static bool PlacesAt(EntityType type, string clip, string room) =>
        type == EntityType.PharlidDiver && clip == "Attack End" ||
        type == EntityType.BayPirateHookshot && clip == "Downslash Swipe" ||
        type == EntityType.CogworkDancers && room == Dancers && clip is "Drop Slash" or "Catch Spin" or "Catch Alone";

    /// <summary>The Cogwork Dancers' room (the Clover Dancers are of the same type). The copies are in it; the originals are
    /// in its boss scene, Cog_Dancers_boss.</summary>
    private const string Dancers = "Cog_Dancers";

    /// <summary>Whether a copied action leaves a body that eases to its sent places where it is: put somewhere by the
    /// action, a dancer showed there for one frame and was gone again until her place came.</summary>
    public static bool LeavesPlace(string room, bool eases) => eases && room == Dancers && PlacesLandings();

    /// <summary>Whether the scene host's game sends this enemy's place and turn with each clip, in the clip's own frame:
    /// a dancer's pose came first and her turn 10 to 79 ms after it (NOTES 3027).</summary>
    public static bool SendsWithClip(EntityType type, string room) => type == EntityType.CogworkDancers && room == Dancers;

    /// <summary>Not inlined: the twin, Library_09's and Library_12's rows with --skip, skips it (it then gives false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlacesLandings() => true;
}
