using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.1 World, NOTES 2808) The rooms whose Silk Heart a player is taking: from its touch (its run's first state, or the
/// memory entered) until that player is in another room or gone. The game sets the boss's win only as that memory ends,
/// so a player who came into the room meanwhile met the boss again (probe_heart_both "again": the Ward boss's fight, in
/// that player's game alone). The server keeps this and tells every game. Locked, as FightRooms is: the server's calls come
/// on more than one thread. Unity-free for the tests.
/// </summary>
internal sealed class HeartsOn {
    private readonly IReadOnlyList<CutsceneEntry> _catalog;
    private readonly Dictionary<ushort, string> _rooms = new();

    public HeartsOn(IReadOnlyList<CutsceneEntry> catalog) => _catalog = catalog;

    /// <summary>The rooms, one word for the games ("" for none).</summary>
    public string Word {
        get {
            lock (_rooms) return string.Join("|", _rooms.Values.Distinct().OrderBy(r => r, System.StringComparer.Ordinal));
        }
    }

    /// <summary>A player's cutscene of this name started: whether the word changed.</summary>
    public bool Started(ushort player, string name) {
        lock (_rooms) {
            return Set(player, _catalog.FirstOrDefault(e => e.OneReward && e.Name == name)?.Scenes[0] ?? _rooms.GetValueOrDefault(player));
        }
    }

    /// <summary>A player came into a room: whether the word changed.</summary>
    public bool Entered(ushort player, string scene) => Set(player, CutsceneCatalog.HeartOf(_catalog, scene)?.Scenes[0]);

    /// <summary>A player left the game: whether the word changed.</summary>
    public bool Gone(ushort player) => Set(player, null);

    /// <summary>The server stopped: its players are gone with no word of it, and the next session may be another save's.</summary>
    public void Clear() {
        lock (_rooms) _rooms.Clear();
    }

    private bool Set(ushort player, string? room) {
        lock (_rooms) {
            var before = Word;
            if (room == null) _rooms.Remove(player);
            else _rooms[player] = room;
            return Word != before;
        }
    }
}
