using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3736) The boards the mansion's attendant puts up for the catches handed in, and the catches hung on them
/// (<see cref="MansionBoards"/>). The script does both in the game of the player who hands them in alone; the others drew
/// them at the room's next load, though their saves had both at once. Unity-free, so it is tested without the game.
/// </summary>
internal static class MansionBoardRule {
    /// <summary>The state of the attendant's script that puts the boards up.</summary>
    public const string PutsUp = "Put Boards Up";

    /// <summary>Whether this game puts its own boards up: another game told it did, this save has the wish done, they are not
    /// up here yet, and the script is past the load's own look at the save.</summary>
    public static bool GoUp(bool told, bool wishDone, bool up, string state) => told && wishDone && !up && Loaded(state);

    public static bool Loaded(string state) => state is not ("" or "Init" or "Full Boards?" or PutsUp);

    /// <summary>The catches this save has as handed in with no picture on a board here, each once: tried holds those hung
    /// before, and gets these.</summary>
    public static List<string> ToHang(IEnumerable<string> handedIn, ICollection<string> hung, HashSet<string> tried) =>
        handedIn.Where(name => !hung.Contains(name) && tried.Add(name)).ToList();
}
