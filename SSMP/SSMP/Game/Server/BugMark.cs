using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SSMP.Game.Server;

/// <summary>
/// How often each player may send a /bug, counted at the host: one every <see cref="Gap"/>. A refused one is told to
/// its sender once in a gap, in their own chat only, so a flood shows neither in the others' chats and logs nor as a
/// flood of refusals. A gap is long enough to stop a flood and short enough that a real report never meets it.
/// Kept free of Unity types so it can be tested without the game.
/// </summary>
internal sealed class BugLimit {
    /// <summary>
    /// The shortest time between two of one player's marks.
    /// </summary>
    public static readonly TimeSpan Gap = TimeSpan.FromSeconds(10);

    /// <summary>
    /// What a /bug gets: sent; refused, the sender told; or refused again in the same gap, nothing said.
    /// </summary>
    public enum Answer { Sent, Refused, RefusedAgain }

    /// <summary>
    /// Each player's last sent mark and whether a refusal was told since. Commands may come from the network thread.
    /// </summary>
    private readonly Dictionary<ushort, (DateTime Sent, bool Told)> _last = new();

    /// <summary>
    /// Whether this player's /bug at this time is sent, and if not whether to tell them.
    /// </summary>
    /// <param name="player">The sender's id.</param>
    /// <param name="now">The host's clock.</param>
    public Answer Ask(ushort player, DateTime now) {
        lock (_last) {
            if (!_last.TryGetValue(player, out var last) || now - last.Sent >= Gap) {
                _last[player] = (now, false);
                return Answer.Sent;
            }

            _last[player] = (last.Sent, true);
            return last.Told ? Answer.RefusedAgain : Answer.Refused;
        }
    }

    /// <summary>
    /// What the sender of a refused mark is told.
    /// </summary>
    public static string Refusal => $"Your /bug was not sent: one every {Gap.TotalSeconds:0} s per player.";
}

/// <summary>
/// The line a player's /bug puts into every player's log. Kept free of Unity types so it can be tested without the
/// game.
/// </summary>
internal static class BugMark {
    /// <summary>
    /// How every bug mark starts, in the chat and in the logs.
    /// </summary>
    public const string Prefix = "[BUG] ";

    /// <summary>
    /// The longest note a mark keeps.
    /// </summary>
    public const int MaxNote = 80;

    /// <summary>
    /// A note a player typed, safe for one log line: control characters and line or paragraph separators become
    /// spaces, runs of spaces one, trimmed, and cut to <see cref="MaxNote"/> characters. The note comes from a
    /// client, so nothing in it may start a line of its own.
    /// </summary>
    /// <param name="raw">The note as typed, or null.</param>
    /// <param name="maxLength">The longest result.</param>
    public static string Clean(string? raw, int maxLength = MaxNote) {
        var text = new StringBuilder();
        foreach (var c in raw ?? "") {
            var space = char.IsControl(c) || char.IsWhiteSpace(c) ||
                        char.GetUnicodeCategory(c) is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
            if (!space) {
                text.Append(c);
            } else if (text.Length > 0 && text[text.Length - 1] != ' ') {
                text.Append(' ');
            }
        }

        var cleaned = text.ToString().TrimEnd();
        return cleaned.Length <= maxLength ? cleaned : cleaned.Substring(0, maxLength).TrimEnd();
    }

    /// <summary>
    /// The mark: when, who typed it, their note, and the room each player is in.
    /// </summary>
    /// <param name="time">The host's clock when the mark was made.</param>
    /// <param name="who">The name of the player who typed it.</param>
    /// <param name="note">The note as typed, or null.</param>
    /// <param name="players">Every player's name and room (null before their first room).</param>
    public static string Line(DateTime time, string who, string? note, IEnumerable<(string Name, string? Room)> players) {
        var cleaned = Clean(note);
        var rooms = string.Join(", ", players.Select(p => $"{p.Name} in {p.Room ?? "no room yet"}"));
        return $"{Prefix}{time:yyyy-MM-dd HH:mm:ss} {who}" + (cleaned.Length > 0 ? $": \"{cleaned}\"" : "") +
               $" | {rooms}";
    }
}
