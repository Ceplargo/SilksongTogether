using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game;

/// <summary>
/// (0.7.3) Which story scenes each player has seen, so one a player missed plays at their own first visit. The game keeps
/// one value per scene, shared by the group (doors, quests and enemies read it); each player's own entries here say
/// whether that player still has to see it. They are kept in the player's own <see cref="FieldName"/>, a text list only
/// the game's unused Godhome code reads: the host's in its game save, a friend's in the mod save. No entry: the shared
/// value counts. Kept free of Unity types so it can be tested without the game; public, for BossRule reads it.
/// </summary>
public static class OwnScenes {
    /// <summary>The PlayerData list that holds a player's entries.</summary>
    public const string FieldName = "unlockedBossScenes";

    /// <summary>The scenes' shared values, each with another scene's that counts as seen with it, or null.</summary>
    private static readonly Dictionary<string, string?> Scenes = new() {
        // the Last Judge's gate; its film is the arrival too, and Coral_10 behind it sets that value only once per save
        ["SeenLastJudgeGateOpen"] = "visitedCitadel",
        ["visitedCitadel"] = null,
        ["SeenBelltownCutscene"] = null, // Bellhart's arrival
        ["bayIntroSequenceCompleted"] = null, // the Sea of Sorrow's opening, from the chapel to the bay's house
        ["laceMeetCitadel"] = null, // (0.7.4) Lace in the Citadel's halls
        ["encounteredLaceBlastedBridge"] = null // (0.7.4) Lace at the Blasted Steps, or in the Sinner's Road in their place
    };

    private const string UnseenMark = "unseen:";
    private const string SeenMark = "seen:";

    /// <summary>Only in the host's list: set before this version, in a save with friends. Seen by everyone.</summary>
    private const string AllMark = "all:";

    /// <summary>
    /// The host's start: every scene gets its entry in the host's list, and in each stored friend's that needs one.
    /// </summary>
    /// <param name="host">The host's list, changed in place.</param>
    /// <param name="friends">The stored friends' lists, changed in place.</param>
    /// <param name="set">Whether a scene's shared value is set in the save.</param>
    public static void AtHostStart(List<string> host, IReadOnlyCollection<List<string>> friends, Func<string, bool> set) {
        foreach (var name in Scenes.Keys) {
            if (!set(name)) {
                Put(host, UnseenMark, name);
                foreach (var friend in friends) Put(friend, UnseenMark, name);
                continue;
            }

            if (Mark(host, name) == null) {
                // a friend with an entry is of this version, and the host's own was lost with an unsaved game: not "before"
                var before = friends.Count > 0 && friends.All(f => Mark(f, name) == null);
                Put(host, before ? AllMark : SeenMark, name);
            }

            if (Mark(host, name) == AllMark) continue;
            foreach (var friend in friends.Where(f => Mark(f, name) == null)) Put(friend, UnseenMark, name);
        }
    }

    /// <summary>The stored friends' stores: every player's but the host's, which the mod save keeps too.</summary>
    public static IEnumerable<T> OfFriends<T>(IReadOnlyDictionary<string, T> stores, string? hostAuthKey) =>
        stores.Where(p => p.Key != hostAuthKey).Select(p => p.Value);

    /// <summary>The list of a player who joins the save for the first time.</summary>
    /// <param name="host">The host's list.</param>
    public static List<string> ForNewFriend(IReadOnlyCollection<string>? host) =>
        Scenes.Keys.Where(name => Mark(host, name) != AllMark).Select(name => UnseenMark + name).ToList();

    /// <summary>Whether a save value is one of the scenes kept per player.</summary>
    public static bool IsScene(string name) => Scenes.ContainsKey(name);

    /// <summary>Whether the player with this list still has to see the scene.</summary>
    public static bool Unseen(IReadOnlyCollection<string>? own, string name) => Mark(own, name) == UnseenMark;

    /// <summary>The player with this list has seen the scene.</summary>
    /// <returns>Whether the list changed.</returns>
    public static bool MarkSeen(List<string> own, string name) {
        if (!Scenes.TryGetValue(name, out var with)) return false;
        var changed = with != null && MarkSeen(own, with);
        if (Mark(own, name) is SeenMark or AllMark) return changed;
        Put(own, SeenMark, name);
        return true;
    }

    private static string? Mark(IReadOnlyCollection<string>? own, string name) => own == null || !Scenes.ContainsKey(name)
        ? null
        : new[] { UnseenMark, SeenMark, AllMark }.FirstOrDefault(mark => own.Contains(mark + name));

    private static void Put(List<string> own, string mark, string name) {
        own.RemoveAll(entry => entry == UnseenMark + name || entry == SeenMark + name || entry == AllMark + name);
        own.Add(mark + name);
    }
}
