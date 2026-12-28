using System.Collections.Generic;

namespace BossRule;

/// <summary>
/// (0.4 enemies A, 3c A; a report of 2026-11-11) A player's hero hidden in its own game, told to the room
/// (<see cref="HeroHides"/>): the message, when it goes, and which one a game keeps. Unity-free, so BossRule.Tests
/// compiles it without the game.
/// </summary>
internal static class HeroHide {
    public const string Prefix = "Hero Shown: ";

    /// <summary>The room state: the player's name, 1 if its hero shows and 0 if hidden, and the sender's count.</summary>
    public static string Message(string name, bool shown, int seq) => $"{name}|{(shown ? 1 : 0)}|{seq}";

    /// <summary>A received state's name, whether that hero shows and its count; null if it is not one.</summary>
    public static (string Name, bool Shown, int Seq)? Parse(string text) {
        var last = text.LastIndexOf('|');
        var bar = last > 0 ? text.LastIndexOf('|', last - 1) : -1;
        if (bar <= 0 || last != bar + 2 || text[bar + 1] is not ('0' or '1') ||
            !int.TryParse(text.Substring(last + 1), out var seq)) return null;
        return (text.Substring(0, bar), text[bar + 1] == '1', seq);
    }

    /// <summary>
    /// Whether this game tells the room now: on a change only, never in a scene change (SSMP shows a player's copy as it
    /// comes into a room), and a room's first look only when hidden (a copy comes in shown).
    /// </summary>
    public static bool Sends(bool shown, bool? last, bool transitioning) =>
        !transitioning && last != shown && (last != null || !shown);

    /// <summary>
    /// (0.7.2) Whether that state of a glob is the Slab Jailer's spit holding this game's hero: the glob hides the hero
    /// and draws it itself, in this game alone, so the other games keep the player's copy (NOTES 3366).
    /// </summary>
    public static bool SpitHolds(string? state) =>
        state is "Gooped Start" or "Hit L" or "Hit R" or "Gooped Hit" or "Gooped Land" or "Struggle Ready" or "Struggle";

    /// <summary>Whether a received count is newer than the last kept from that player (an older one under lag is
    /// dropped: a hide then show 0.1 s apart must end shown).</summary>
    public static bool Newer(int seq, int? last) => last == null || seq > last;
}

/// <summary>
/// (0.5.1) The other players' copies this game hides (<see cref="HeroHides"/>): which are hidden and each sender's last
/// count. Unity-free, so BossRule.Tests reaches it; HeroHides sets the renderers.
/// </summary>
internal sealed class HiddenCopies {
    private readonly Dictionary<string, int> _kept = new();
    private readonly HashSet<string> _hidden = new();

    public int Count => _hidden.Count;

    public List<string> Names() => new(_hidden);

    /// <summary>A received state: that player's name and whether its copy shows, or null when not one or older than the
    /// last kept (under lag a hide then a show 0.1 s apart must end shown).</summary>
    public (string Name, bool Shown)? Heard(string text) {
        if (HeroHide.Parse(text) is not var (name, shown, seq)) return null;
        if (!HeroHide.Newer(seq, _kept.TryGetValue(name, out var had) ? had : null)) return null;
        _kept[name] = seq;
        return (name, shown);
    }

    /// <summary>Whether that player's copy is hidden.</summary>
    public bool Hides(string name) => _hidden.Contains(name);

    /// <summary>That player's copy set shown or hidden.</summary>
    public void Set(string name, bool shown) {
        if (shown) _hidden.Remove(name);
        else _hidden.Add(name);
    }

    /// <summary>That player left this room or the game: whether its copy was hidden (it shows again). A player who
    /// comes back counts from 1 again.</summary>
    public bool Left(string name) {
        _kept.Remove(name);
        return _hidden.Remove(name);
    }

    /// <summary>
    /// That player's copy came into this room: whether it is drawn (always). SSMP hands out pooled copies without touching
    /// their renderer and drops a player's leave when this game left that room first, so a copy recycled while its hero
    /// hid came back hidden about 63 room entries later (gate 2026-12-02_122123's widow_bind; probe_copy_pool). A hero
    /// still hidden tells the room again: its first look in a new room, or Joined when the other game comes in.
    /// </summary>
    public bool Entered(string name) {
        _hidden.Remove(name);
        return true;
    }
}
