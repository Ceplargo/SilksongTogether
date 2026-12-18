using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (coop, 0.7; NOTES 2609) The children that left an arena's wave without being killed, told by the game that runs the
/// room. An arena ends a wave on the children its started waves still have (BattleScene.DoCheckEnemiesNew), and some
/// leave unfought: Ant_05b's second scout steps out of Wave 1, digs in and destroys itself. A following game's hidden
/// original never did, so once the runner quit the wave never ended and the players stayed shut in. A child is named by
/// its wave, its place among the wave's children as the room loaded, and its name. Unity-free, so it is tested without
/// the game.
/// </summary>
internal static class ArenaLeft {
    /// <summary>A follow message's state that lists them: "Arena Left: ", the arena's path, then four fields each.</summary>
    public const string Prefix = "Arena Left: ";

    /// <summary>One child that left: its wave, how many children the wave had as the room loaded, its place, its name.</summary>
    public readonly struct Entry(int wave, int count, int at, string name) {
        public readonly int Wave = wave, Count = count, At = at;
        public readonly string Name = name;
    }

    /// <summary>
    /// Whether a child the room loaded with left its wave unfought. inWave: it is still its wave's child. hp: its
    /// HealthManager's, null with none (Dust_03's runners). A killed one (0 or less) goes by ArenaWave.Gone.
    /// </summary>
    public static bool Is(bool inWave, int? hp) => !inWave && !ArenaWave.Gone(hp);

    /// <summary>The message's text: the whole list each time, so one back in its wave is off it again.</summary>
    public static string Message(string path, IEnumerable<Entry> left) =>
        path + string.Concat(left.Select(e => $"|{e.Wave}|{e.Count}|{e.At}|{e.Name}"));

    /// <summary>The arena's path and its list, or null if the text is not one.</summary>
    public static (string Path, List<Entry> Left)? Parse(string text) {
        var parts = text.Split('|');
        if (parts[0] == "" || parts.Length % 4 != 1) return null;
        var left = new List<Entry>();
        for (var i = 1; i < parts.Length; i += 4) {
            if (!int.TryParse(parts[i], out var wave) || !int.TryParse(parts[i + 1], out var count) ||
                !int.TryParse(parts[i + 2], out var at)) return null;
            left.Add(new Entry(wave, count, at, parts[i + 3]));
        }

        return (parts[0], left);
    }

    /// <summary>
    /// What a game that takes the room over takes out of its waves (Out), from its own notes (noted: each wave's
    /// children's names as the room loaded here). A wave whose notes differ from the runner's, in number or in a listed
    /// child's name, is left whole (Differ).
    /// </summary>
    public static (List<Entry> Out, List<int> Differ) Takes(IReadOnlyList<string[]> noted, IEnumerable<Entry> left) {
        List<Entry> take = [];
        List<int> differ = [];
        foreach (var wave in left.GroupBy(e => e.Wave)) {
            var mine = wave.Key >= 0 && wave.Key < noted.Count ? noted[wave.Key] : [];
            if (wave.All(e => e.Count == mine.Length && e.At >= 0 && e.At < mine.Length && mine[e.At] == e.Name)) take.AddRange(wave);
            else differ.Add(wave.Key);
        }

        return (take, differ);
    }
}
