using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Server.Save;

/// <summary>
/// (coop, 0.7.4, Steel Soul with friends) A Steel Soul save's run: who of everyone that has played in it is dead for good,
/// and when it is over. Players are named by their auth key; whether one is in the game now plays no part, so no quit,
/// crash or lost connection ends a run by itself.
/// </summary>
internal static class SteelRun {
    /// <summary>
    /// Everyone who has played in the save: those whose things it holds, and those it only knows by name yet. A death goes to
    /// disk at once, with the names; a friend who joined since the last save has nothing else there.
    /// </summary>
    public static List<string> Played(IEnumerable<string> saved, IEnumerable<string> names) => saved.Union(names).ToList();

    /// <summary>Whether the run is over: every player on record in the save is dead for good.</summary>
    public static bool Over(bool steel, IReadOnlyCollection<string> played, ICollection<string> dead) =>
        steel && played.Count > 0 && played.All(dead.Contains);

    /// <summary>
    /// Whether a player who leaves the game dies for good by it: one who has just died (dying) and quits before the server has
    /// the word of it. Their game's own goodbye says so; silence (a crash, a lost connection) never does.
    /// </summary>
    public static bool QuitKills(bool steel, bool dying, bool byWord, bool dead) => steel && dying && byWord && !dead;

    /// <summary>The dead as they were before the last of them: what the copy kept from before a run's end holds.</summary>
    public static List<string> BeforeTheLast(List<string>? dead) => (dead ?? []).SkipLast(1).ToList();

    /// <summary>The names of those who still live.</summary>
    public static List<string> Living(
        IEnumerable<string> played, ICollection<string> dead, Dictionary<string, string> names
    ) => played.Where(key => !dead.Contains(key)).Select(key => names.GetValueOrDefault(key, "a friend")).ToList();
}
