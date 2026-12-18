using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7 sounds A, NOTES 1721) A Hunter's March trap plate (Ant_04, Ant_04_left, Bone_East_18b: "Hunter Trap Plate",
/// its Control FSM) comes back up from Wait For Hero Clear once its GetDistance to the Hero global, this game's own hero,
/// is over 5 units. In the other game TrapFollow set it off for a player who still stands on it, so it came up about 4 s
/// later (its Reset Timer) under that player's copy, with its rise sound. Here its distance is the nearest of this game's
/// hero and the room's other players. Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class PlateClears {
    public const string State = "Wait For Hero Clear";

    /// <summary>Whether a GetDistance is in a trap plate's wait for the hero to clear it, read first: the FSM's name and
    /// state are kept strings, where the owner's name is a new one on each read (the project, request 12: every
    /// GetDistance in the game runs the postfix).</summary>
    public static bool InState(string? fsm, string? state) => fsm == "Control" && state == State;

    /// <summary>The owner's half: a trap plate's own object.</summary>
    public static bool IsPlate(string? owner) =>
        owner != null && owner.StartsWith("Hunter Trap Plate", StringComparison.Ordinal);

    /// <summary>The plate's distance: the nearest of this game's hero's (own) and the other players' bodies'.</summary>
    public static float Nearest(float own, IEnumerable<float> others) {
        if (!HoldsForOthers()) return own;
        var nearest = own;
        foreach (var d in others) {
            if (d < nearest) nearest = d;
        }
        return nearest;
    }

    /// <summary>Not inlined: trap_plate's twin skips it, which gives false (the plate waits for its own hero only).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsForOthers() => true;
}
