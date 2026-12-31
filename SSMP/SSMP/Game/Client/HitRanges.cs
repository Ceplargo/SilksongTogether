using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.3) The ranges that say whether a thing takes a hit, where another player's copy counts as near like this
/// game's own hero: its swing is copied and lands here, and the range then refused it. Far from a lever or a breakable
/// wall, a player saw it finish or break with none of the other's hits before (far_hits). Bay_Island's cog levers' "Can
/// Hit Range" lies under the door's prompt, an NPC to SSMP (whose ranges see their own hero only, for talks); a breakable
/// wall's range is counted by the game itself, which counts its own hero alone. Unity-free, so it is tested without the game.
/// </summary>
internal static class HitRanges {
    /// <summary>Whether an alert range is a lever's hit range, by its object's name: never an NPC's talk range.</summary>
    public static bool IsLevers(string rangeName) => rangeName == "Can Hit Range";

    /// <summary>Whether an alert range is a one-way wall's hit range: its name, and the wall's own FSM on the object it
    /// belongs to (null: none). The name alone is Shakra's too.</summary>
    public static bool IsOneWayWalls(string rangeName, string? ownerFsm) =>
        rangeName == "Hero Range" && ownerFsm == "break_floor";

    /// <summary>(0.7.4) Whether an alert range asks whether someone is near to hit the Pinstress asleep in the snow; of the
    /// room dumps' 616 rooms only hers has one of this name.</summary>
    public static bool IsSleepers(string rangeName) => rangeName == "CanHit Range";

    /// <summary>Whether this FSM's trigger count is a breakable wall's hit range.</summary>
    public static bool IsWalls(string fsmName) => fsmName == "breakable_wall_v2";

    /// <summary>The switch far_hits' twin skips (a skipped bool method returns false): only this game's hero counts.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CopiesCount() => true;
}
