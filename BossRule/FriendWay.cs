using System;
using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.7.2) The way to a friend: which exit of this room leads toward another room, and where on the screen's edge a
/// marker toward a place stands. Unity-free, so it is tested without the game.
/// </summary>
internal static class FriendWay {
    /// <summary>doors.txt (tools/make_doors.py): "Room: Next Other" a line.</summary>
    public static Dictionary<string, string[]> Parse(string text) {
        var doors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
            var at = line.IndexOf(": ", StringComparison.Ordinal);
            if (at > 0) doors[line.Substring(0, at)] = line.Substring(at + 2).Trim().Split(' ');
        }

        return doors;
    }

    /// <summary>
    /// Of this room's exits, the one the shortest way to a room starts with, and how many rooms on it is; null when no
    /// way is known. Through rooms this save has visited when there is such a way: another may be shut still.
    /// </summary>
    public static (string Exit, int Rooms)? Next(IReadOnlyDictionary<string, string[]> doors, string from,
        IReadOnlyCollection<string> exits, string to, ICollection<string> visited) =>
        Shortest(doors, from, exits, to, visited.Contains) ?? Shortest(doors, from, exits, to, _ => true);

    private static (string, int)? Shortest(IReadOnlyDictionary<string, string[]> doors, string from,
        IReadOnlyCollection<string> exits, string to, Func<string, bool> open) {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { from };
        var queue = new Queue<(string Room, string Exit, int Rooms)>();
        foreach (var exit in exits) queue.Enqueue((exit, exit, 1));
        while (queue.Count > 0) {
            var (room, exit, rooms) = queue.Dequeue();
            if (string.Equals(room, to, StringComparison.OrdinalIgnoreCase)) return (exit, rooms);
            if (!seen.Add(room) || !open(room) || !doors.TryGetValue(room, out var next)) continue;
            foreach (var one in next) queue.Enqueue((one, exit, rooms + 1));
        }

        return null;
    }

    /// <summary>
    /// The marker's place clear of the game's own HUD (the masks, top left) and of the markers already placed: each
    /// one it meets moves it a step toward the screen's middle.
    /// </summary>
    public static (float X, float Y) Clear(float x, float y, IReadOnlyCollection<(float X, float Y)> placed) {
        if (x < 0.36f && y > 0.78f) y = 0.78f;
        var step = y >= 0.5f ? -0.12f : 0.12f;
        foreach (var other in placed) {
            if (Math.Abs(other.X - x) < 0.1f && Math.Abs(other.Y - y) < 0.1f) y += step;
        }

        return (x, y);
    }

    /// <summary>
    /// Where a marker toward a place stands, both in parts of the screen (0 to 1): at the place itself while it is
    /// within the margin, else where the line to it from the screen's middle meets the margin.
    /// </summary>
    public static (float X, float Y, bool InView) Edge(float x, float y, float margin) {
        var (dx, dy) = (x - 0.5f, y - 0.5f);
        var over = Math.Max(Math.Abs(dx), Math.Abs(dy)) / (0.5f - margin);
        return over <= 1f ? (x, y, true) : (0.5f + dx / over, 0.5f + dy / over, false);
    }
}
