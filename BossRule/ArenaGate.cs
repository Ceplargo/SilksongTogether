using System.Linq;

namespace BossRule;

/// <summary>
/// (coop) Whether a game shuts an ordinary arena's gates now (ArenaGates; the owner, 2026-11-20: "letting the 2nd player
/// enter at any time; gate closes for them when they join an ongoing arena"). Unity-free, so it is tested without the game.
/// </summary>
internal static class ArenaGate {
    /// <summary>
    /// Shut now, as the game alone does: outside a session, in a boss catalog room (StartGate's), once won, for an arena
    /// with no area of its own (its start is a detector's or a lever's: there is no inside to wait for), or with this
    /// game's hero inside the arena. Otherwise the gates wait, open, until that hero walks in.
    /// </summary>
    public static bool ShutsNow(bool inSession, bool catalogRoom, bool completed, bool hasArea, bool heroInside) =>
        !inSession || catalogRoom || completed || !hasArea || heroInside;

    /// <summary>
    /// (coop, 0.6 world A) The bottom of an ordinary arena's reach (ArenaHold's and ArenaGates' inside): its box's, or
    /// the floor right below it when the box floats above one. Greymoor_04's Black Thread arena is started by a band 3.3
    /// high that a hero drops through to the floor about 7.5 below, so a hero standing in the fight read as outside: the
    /// start waited 5 s and its gates stayed open for the fight (NOTES 1267). floors: the floor's height under each of the
    /// box's bottom points, NaN where none lies within reach; every point needs one and the highest counts, so a box over
    /// a pit or beside a ledge reaches no lower than the floor all of it stands over.
    /// </summary>
    public static float ReachBottom(float boxBottom, float[] floors) =>
        floors.Length == 0 || floors.Any(float.IsNaN) ? boxBottom : System.Math.Min(boxBottom, floors.Max());
}
