using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7 hits, C14) A fight whose room counts the hero's deaths in a save value: Moorwing's arenas (Hornet Defeated adds 1
/// to vampireGnatDeaths; Greymoor_07's Garmond Scene shows Garmond and his offer of help once it is 2 or more, while she
/// is unbeaten). SSMP copies her arena object in the other players' games with no FSM of its own, so only the room's
/// game's arena runs, and it counts only its own hero; and while a friend still fights, a down is not a death
/// (Spectate). The room's game adds the other fighters' downs: each once, from its Watch outcome, or at the wipe for the
/// last ones down. Its own hero is counted by its arena, at the wipe's death. A won fight adds nothing: the count is
/// read only while she is unbeaten.
/// </summary>
internal sealed class DeathCount {
    /// <summary>The rooms whose fight counts hero deaths, and the save value it adds to (every room dump's Act 1 ones).</summary>
    public static readonly IReadOnlyDictionary<string, string> Rooms = new Dictionary<string, string> {
        ["Greymoor_05"] = "vampireGnatDeaths",
        ["Greymoor_08"] = "vampireGnatDeaths"
    };

    private readonly HashSet<ushort> _counted = new();

    /// <summary>A new fight: no down counted yet.</summary>
    public void Reset() => _counted.Clear();

    /// <summary>How many of the other fighters' downs this outcome adds to the room's count; a fight's end forgets them.</summary>
    public int Adds(OutcomeKind kind, IReadOnlyList<ushort> players, ushort self) {
        var added = kind == OutcomeKind.Won || !Counts() ? 0 : players.Count(id => id != self && _counted.Add(id));
        if (kind != OutcomeKind.Watch) _counted.Clear();
        return added;
    }

    /// <summary>The twin's switch (CoopQA skip): false counts no other fighter's down, as before the fix.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Counts() => true;
}
