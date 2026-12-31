using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.3) Register events a boss's own FSM sends its room, which a copy, running no FSM, never sent: in the other
/// games the Huge Gull's ruckus went on and the tavern's door stayed shut once she was chased off (GULL LEFT), her stab
/// and stomp broke none of the platforms, and the kelp hulk's cave stayed dark at his roar. Only their own rooms listen
/// (Bay_Island_Tavern, Bay_Cave_11, Coral_33). Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class BossWords {
    /// <summary>Each word, and the one its state sends as it is left (SendEventToRegisterOnExit, which no copy runs).</summary>
    private static readonly Dictionary<string, string?> Words = new() {
        ["RUCKUS STOP"] = null,
        ["TAVERN GULL ROAR"] = null,
        ["GULL LEFT"] = null,
        ["GULL SMASH START"] = "GULL SMASH END",
        ["DREADCLAW WAKE"] = null,
        // (0.7.4) Garmond's Intro Roar in Coral_33: Zaza hides, and only from there does she come out to mourn him
        ["GARMOND ROAR"] = null
    };

    /// <summary>Whether a SendEventToRegister of this event goes to the other games.</summary>
    internal static bool Sends(string? word) => word != null && Words.ContainsKey(word) && SendsToCopies();

    /// <summary>What the copy's room is told when the state that sent this word is left, or null.</summary>
    internal static string? EndOf(string word) => Words.TryGetValue(word, out var end) ? end : null;

    /// <summary>Not inlined: a twin skips it, which gives false: the words stay the scene host's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SendsToCopies() => true;
}
