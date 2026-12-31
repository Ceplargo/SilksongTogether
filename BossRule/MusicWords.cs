using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends, NOTES 4257) Which music each living player hears, whether a story scene opened the dark
/// round them and whether their masks show, as their games tell it, and when a ghost takes each over. Unity-free.
/// </summary>
internal sealed class MusicWords {
    public const float WaitS = 1f;  // its own zones play most of it, a moment after the friend's

    private readonly Dictionary<ushort, (string Cue, ushort Word, bool Wide, bool Masks)> _told = new();
    private (string? Cue, int Ghosts, bool Wide, bool Masks) _said = (null, -1, false, true);
    private (string? Cue, string Room) _taken = (null, "");
    private float _apart = -1f, _wideApart = -1f, _masksApart = -1f;  // since when the two have differed

    /// <summary>In a living player's game: the word to send, or null for none. Again at each word of the dead, whose list
    /// a new ghost is on.</summary>
    public string? Say(string cue, int ghosts, bool wide = false, bool masks = true) {
        if (_said == (cue, ghosts, wide, masks)) return null;
        _said = (cue, ghosts, wide, masks);
        return cue;
    }

    /// <summary>A player's word; one that comes late, after a newer one, changes nothing.</summary>
    public void Told(ushort player, string cue, ushort word, bool wide = false, bool masks = true) {
        if (_told.TryGetValue(player, out var last) && (short) (ushort) (word - last.Word) <= 0) return;
        _told[player] = (cue, word, wide, masks);
    }

    /// <summary>In a ghost's game, each frame beside its friend: the cue to play now ("" for silence), or null. A cue is
    /// taken once a room: what plays after it is the room's own.</summary>
    public string? Take(ushort watched, string own, string room, float now) {
        if (!Waited(ref _apart, _told.TryGetValue(watched, out var its) && its.Cue != own && _taken != (its.Cue, room), now)) return null;
        _taken = (its.Cue, room);
        return its.Cue;
    }

    /// <summary>In a ghost's game, each frame beside its friend: whether to open the dark round them now. Only open: a dark
    /// place closes it by its own zone.</summary>
    public bool Opens(ushort watched, bool wide, float now) =>
        Waited(ref _wideApart, _told.TryGetValue(watched, out var its) && its.Wide && !wide, now);

    /// <summary>In a ghost's game, each frame beside its friend: whether its masks go the friend's way now.</summary>
    public bool TurnsMasks(ushort watched, bool masks, float now) =>
        Waited(ref _masksApart, _told.TryGetValue(watched, out var its) && its.Masks != masks, now);

    /// <summary>Whether the two have now differed for WaitS; then the wait begins anew.</summary>
    private static bool Waited(ref float since, bool differ, float now) {
        if (!differ) since = -1f;
        else if (since < 0f) since = now;
        if (!differ || now - since < WaitS) return false;
        since = -1f;
        return true;
    }

    /// <summary>A new room: its cue may be taken again.</summary>
    public void NewRoom() => (_taken, _apart, _wideApart, _masksApart) = ((null, ""), -1f, -1f, -1f);

    public void Reset() {
        _told.Clear();
        _said = (null, -1, false, true);
        NewRoom();
    }
}
