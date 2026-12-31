using System.Collections.Generic;
using System.Linq;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends) Who is dead for good, as the server told this game: a ghost, with no hero, who only
/// watches (GhostHero). The one place every other part asks.
/// </summary>
internal static class Ghosts {
    private static readonly HashSet<ushort> Others = new();
    private static readonly Dictionary<ushort, (string Room, int Word)> Rooms = new();
    private static int _rooms;

    /// <summary>How many words of the dead the server has sent.</summary>
    public static int Words { get; private set; }

    public static IClientManager? Client;

    /// <summary>Whether this game's own player is one.</summary>
    public static bool Here { get; private set; }

    /// <summary>The friend this ghost watches, or null: no ghost here, or nobody who lives is in the game.</summary>
    public static ushort? Watched { get; private set; }

    /// <summary>Whether everyone who has played in the save is dead for good: the run's end.</summary>
    public static bool Over { get; private set; }

    /// <summary>Whether the server's save is a Steel Soul one; null before its first word.</summary>
    public static bool? Steel { get; private set; }

    /// <summary>Whether nobody else has ever played in the save: its Steel Soul is the game's own.</summary>
    public static bool PlayedAlone { get; private set; }

    /// <summary>The names of those who live, in the game or not.</summary>
    public static IReadOnlyList<string> Living { get; private set; } = [];

    /// <summary>Whether any other player is one.</summary>
    public static bool Any => Others.Count > 0;

    /// <summary>Whether that other player is one.</summary>
    public static bool Is(ushort id) => Others.Contains(id);

    /// <summary>The watched friend's copy in this room, or null while they are in another.</summary>
    public static GameObject? WatchedObject =>
        Watched is { } id && Client!.TryGetPlayer(id, out var p) && p!.IsInLocalScene ? p.PlayerObject : null;

    /// <summary>The name of the watched friend.</summary>
    public static string WatchedName => Watched is { } id && Client!.TryGetPlayer(id, out var p) ? p!.Username : "";

    /// <summary>The room the watched friend is in, as the server told it, and the number of that word.</summary>
    public static (string Room, int Word) WatchedRoom =>
        Watched is { } id && Rooms.TryGetValue(id, out var room) ? room : ("", -1);

    public static void Word(GhostWord word) {
        Words++;
        (Steel, Over, Living, PlayedAlone) = (word.Steel, word.Over, word.Living, word.PlayedAlone);
        Told(word.Here, word.Others);
    }

    /// <summary>The server's word: every other player who is a ghost, and whether this one is.</summary>
    public static void Told(bool here, IEnumerable<ushort> others) {
        if (here != Here) Debug.Log($"[BossRule] This player is {(here ? "dead for good" : "no ghost")}");
        Here = here;
        Others.Clear();
        Others.UnionWith(others);
        Watch(false);
    }

    /// <summary>With no server: this slot's own player, by the save's list (SteelAlone).</summary>
    public static void Alone(bool here, IReadOnlyList<string> living) {
        Living = living;
        Over = here && living.Count == 0;
        Told(here, []);
    }

    /// <summary>The server's word: that player came into that room.</summary>
    public static void InRoom(ushort player, string room) => Rooms[player] = (room, ++_rooms);

    /// <summary>Once a frame in a ghost's game, and at each word: whom it watches (WatchRule); next: Attack pressed.</summary>
    public static void Watch(bool next) => Watched = !Here || Client == null ? null
        : WatchRule.Whom(Watched, Client.Players.Select(p => p.Id).Where(id => !Is(id)).ToList(), next);

    /// <summary>A connection begins or ends: nothing is known until the server's word.</summary>
    public static void Reset() {
        (Here, Over, Steel, Living, PlayedAlone, Watched) = (false, false, null, [], false, null);
        Others.Clear();
        Rooms.Clear();
    }
}
