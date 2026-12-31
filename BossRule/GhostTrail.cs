using System;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends) When a ghost's game changes room: at each word that the watched friend came into one,
/// the same room again too, as that one starts anew for the friend. Unity-free.
/// </summary>
internal sealed class GhostTrail {
    /// <summary>How long a room change may take before it is asked for again.</summary>
    public const double LateS = 15;

    private string _room = "";
    private int _word = -1;
    private double _asked;

    /// <summary>Whether the last answer was a second ask, the first one having led nowhere.</summary>
    public bool Late { get; private set; }

    /// <summary>A friend to watch from now on; the room this game is in already is not loaded again.</summary>
    /// <param name="here">This game's room.</param>
    /// <param name="room">The friend's.</param>
    /// <param name="word">The number of the word that said so.</param>
    public void Watch(string here, string room, int word) => (_room, _word) = Same(here, room) ? (room, word) : ("", -1);

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The room to go to now, or null.</summary>
    public string? Next(double now, string here, bool busy, string room, int word) {
        if (busy || room == "") return null;
        Late = word == _word && room == _room;
        if (Late && (Same(here, room) || now - _asked < LateS)) {
            Late = false;
            return null;
        }

        (_room, _word, _asked) = (room, word, now);
        return room;
    }
}
