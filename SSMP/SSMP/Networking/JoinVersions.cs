using System;

namespace SSMP.Networking;

/// <summary>
/// (coop) Unity-free: whether a joining player's versions are the host's, and what each screen says when they aren't.
/// Two co-op versions write each other's save values into the wrong flags; two game versions hold other rooms, enemies
/// and values. The game's version travels as one more entry of the add-on list, which builds before 0.7.2 read as an
/// add-on of its own: they refuse by the co-op version first, in words, and a new part of the message they could not
/// read at all.
/// </summary>
internal static class JoinVersions {
    /// <summary>The add-on list's entry for the game itself.</summary>
    internal const string Game = "Silksong";

    /// <summary>BossRule, whose version is the co-op zip's.</summary>
    internal const string Coop = "BossRule";

    /// <summary>
    /// The first of the two versions that differs, as the line for the friend's connect screen and the one for the
    /// players already in; null when neither does. A version one side doesn't name is not compared.
    /// </summary>
    /// <param name="versionOf">An entry's version on the host's side and on the friend's, null for none.</param>
    /// <param name="friend">The joining player's name.</param>
    internal static (string ToFriend, string ToPlayers)? Refusal(
        Func<string, (string? Host, string? Friend)> versionOf,
        string friend
    ) {
        foreach (var (entry, what, rule) in new[] {
                     (Coop, "co-op", "You both need the same zip."),
                     (Game, "game version", "Both games need the same version.")
                 }) {
            var (host, theirs) = versionOf(entry);
            if (host == null || theirs == null || host == theirs) {
                continue;
            }

            // which side updates, when both read as versions
            var older = Version.TryParse(host, out var h) && Version.TryParse(theirs, out var f) ? f.CompareTo(h) : 0;
            var (friendDoes, playersDo) = older switch {
                < 0 => (" Update yours.", $" {friend} has to update."),
                > 0 => (" The host has to update.", " Update yours."),
                _ => ("", "")
            };
            return ($"you have {what} {theirs}, the host has {host}. {rule}{friendDoes}",
                $"{friend} can't join: they have {what} {theirs}, you have {host}.{playersDo}");
        }

        return null;
    }
}
