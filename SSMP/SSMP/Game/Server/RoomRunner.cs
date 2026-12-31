using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Server;

/// <summary>
/// (coop, 0.7.4, Steel Soul with friends) Who runs a room when some of its players are dead for good: such a player only
/// watches, and their game may lie a room behind, so it never runs one. The switch off is the check's twin.
/// </summary>
internal static class RoomRunner {
    /// <summary>Whether the player who comes in runs the room.</summary>
    /// <param name="dead">Whether they are dead for good.</param>
    /// <param name="ranItLast">Whether they ran this room when they left it.</param>
    /// <param name="othersDead">For each player already in it, whether they are.</param>
    public static bool Enters(bool dead, bool ranItLast, IEnumerable<bool> othersDead) =>
        !(dead && PassesOver()) && (ranItLast || othersDead.All(other => other && PassesOver()));

    /// <summary>The index of the player who runs the room once the one who did is out of it, or -1 for none.</summary>
    public static int Next(List<bool> dead) => dead.FindIndex(other => !(other && PassesOver()));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PassesOver() => true;
}
