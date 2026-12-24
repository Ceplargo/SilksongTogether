using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.5 World B, 5d) The Dust Maze's trap layout: each room's Mist Maze Controller picks trap sets from its Trap Sets
/// child at random (GetRandomChildSceneSeed: GameManager's SceneSeededRandom, a new seed per game on entry), turns each
/// pick on and moves it to the scene's root; a Level Set's ActivateRandomChildren then turns on some of its traps, from
/// the same random. Each game drew its own: Dust_Maze_08's host picked Level Sets (2) and (5) where the friend picked
/// (10) and (12) (probe_maze_picks). A game that is not its room's scene host takes the scene host's layout
/// (<see cref="MazeFollow"/>), which names each picked set and the traps on in it.
/// </summary>
internal static class MazeLayouts {
    /// <summary>A room word's prefix: "Maze:" then a layout word, or <see cref="Ask"/>.</summary>
    public const string Prefix = "Maze:";

    /// <summary>A following game's ask for the scene host's layout.</summary>
    public const string Ask = "?";

    /// <summary>The controller's FSM and the child its picks come from.</summary>
    public const string Fsm = "mist_maze_controller";
    public const string Sets = "Trap Sets";

    // the controller's states once Set Traps has picked (Get Trap Count's SKIP comes here too, with no traps)
    private static readonly string[] Done = [
        "Get Wraith Count", "Set Wraiths", "State 1", "Check Music Level", "Music Lv1", "Music Lv2", "Music Lv3",
        "Music Area Entry", "Tension"
    ];

    /// <summary>Whether a room can have a maze controller: the Dust Maze's rooms only (of the game's 546 rooms, ten of its
    /// twelve; NOTES 3009).</summary>
    public static bool Maze(string scene) => scene.StartsWith("Dust_Maze_", StringComparison.Ordinal);

    /// <summary>Whether the controller is past its trap picks.</summary>
    public static bool PicksDone(string? state) => state != null && Array.IndexOf(Done, state) >= 0;

    /// <summary>
    /// Whether an object is left alone: SSMP's entity copies follow the Mite Traps (EntityRegistry, ChildrenActivation),
    /// so switching one here would fight them.
    /// </summary>
    public static bool Kept(string name) => name.StartsWith("Mite Trap", StringComparison.Ordinal);

    /// <summary>Whether a pick is a set of traps (its children follow the layout), not a single trap (its children are
    /// its own parts: a dropper's colliders and damagers, which its FSM runs).</summary>
    public static bool IsSet(string name) => name.StartsWith("Level Set", StringComparison.Ordinal);

    /// <summary>The layout word: each picked set "=" the traps on in it (","), joined by ";".</summary>
    public static string Word(IEnumerable<(string Set, IEnumerable<string> On)> picks) =>
        string.Join(";", picks.Select(p => p.Set + "=" + string.Join(",", p.On)));

    /// <summary>A layout word read back: each picked set and the traps on in it; null for a word that is not one.</summary>
    public static Dictionary<string, HashSet<string>>? Parse(string word) {
        if (word == Ask) return null;
        var layout = new Dictionary<string, HashSet<string>>();
        if (word.Length == 0) return layout;  // no picks (a controller whose trap count came to none)
        foreach (var part in word.Split(';')) {
            var eq = part.IndexOf('=');
            if (eq <= 0) return null;
            var on = part.Substring(eq + 1);
            layout[part.Substring(0, eq)] = on.Length == 0 ? [] : [..on.Split(',')];
        }

        return layout;
    }

    /// <summary>Whether a following game's candidate (a picked set or trap, or one left under Trap Sets) is on.</summary>
    public static bool Wants(Dictionary<string, HashSet<string>> layout, string pick) => layout.ContainsKey(pick);

    /// <summary>(0.6 World B, Task 6c) A layout key for one of the room's ActivateRandomChildren: "@" and its path from
    /// the scene's root (a pick's name never starts with "@"); its value is the places of its children on.</summary>
    public const string At = "@";

    public static string RandomKey(string path) => At + path;

    /// <summary>The scene host's randoms read back: each one's path and the places (sibling indices) of its children on.
    /// </summary>
    public static IEnumerable<(string Path, HashSet<int> On)> Randoms(Dictionary<string, HashSet<string>> layout) =>
        layout.Where(kv => kv.Key.StartsWith(At, StringComparison.Ordinal)).Select(kv => (kv.Key.Substring(At.Length),
            new HashSet<int>(kv.Value.Select(v => int.TryParse(v, out var i) ? i : -1).Where(i => i >= 0))));

    /// <summary>Whether a trap in a picked set is on in the scene host's layout.</summary>
    public static bool WantsTrap(Dictionary<string, HashSet<string>> layout, string set, string trap) =>
        layout.TryGetValue(set, out var on) && on.Contains(trap);
}
