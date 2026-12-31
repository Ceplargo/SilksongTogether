using System;

namespace BossRule;

/// <summary>
/// (0.7.2) The rules of the shared ride to Lace's tower (LaceLift). Unity-free, so it is tested without the game.
/// </summary>
internal static class LaceLiftRule {
    public const string Place = "at the lift";

    private const float SideU = 5f, BelowU = 1f, AboveU = 7f;

    /// <summary>Whether a hero that far from the middle of the lift's press box (5 wide, on the floor) is at the lift.</summary>
    public static bool AtLift(float dx, float dy) => Math.Abs(dx) <= SideU && dy >= -BelowU && dy <= AboveU;

    /// <summary>The first ride waits as a boss's start does; one after a loss (Lace met before) goes at once.</summary>
    public static bool Holds(bool waitRule, bool riddenBefore, WaitResult result) => waitRule && !riddenBefore && !result.Allowed;

    /// <summary>Whether this game's lift, unlocked in another game while its player was in the room, still waits locked.</summary>
    public static bool OpensHere(bool unlocked, string state) => unlocked && state == "Lock Inspect Idle";

    /// <summary>(0.7.4) Whether the room's gates, opened in another game by its player's first talk at the lectern, are still
    /// shut here: the lectern waits, its quest is begun, the floor gate never moved.</summary>
    public static bool GatesOpenHere(bool questBegun, string state, string floor) =>
        questBegun && state == "Lock Inspect Idle" && floor == "Closed";

    /// <summary>Whether this game's player can be taken in now: the lift waits for its press, and nothing else holds them.</summary>
    public static bool Rides(string state, bool atLift, bool onGround, bool takesInput) =>
        state == "Idle Unlocked" && atLift && onGround && takesInput;
}
