using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4250) A fight that starts by what a player does (bosses.json's start <c>from</c>: Karmelita's challenge,
/// the rest at Bonetown's bench), done by the player whose game does not run the room. The start goes to the boss's own
/// FSM, and the boss is off in that game (SSMP's copy is shown), so nothing heard it: no fight, and Karmelita's challenger
/// stood held. The gate keeps it (StartGate.KeepsOff) and tells the game that runs the room, again and again until the
/// fight is on, or sends it to the real boss itself once this game runs the room. Unity-free.
/// </summary>
internal static class OffStart {
    /// <summary>How long after a word to the running game with no fight yet the next one goes.</summary>
    public const float AgainS = 2f;

    /// <summary>Whether an event sent to that start's FSM is kept: it is the start, and the boss is off here.</summary>
    public static bool Takes(BossStart start, string fsmEvent, bool bodyOn) =>
        start.From != null && !bodyOn && start.Hears(fsmEvent) && Keeps();

    /// <summary>Whether the running game is told now (<paramref name="told"/>: when it last was).</summary>
    public static bool TellsNow(float now, float? told) => told is not { } last || now - last >= AgainS;

    /// <summary>Not inlined: other_challenge's twin skips it (false: lost, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Keeps() => true;

    /// <summary>Whether the spot of a challenge goes off in every game once the fight is on. The game's
    /// takes one press for good, the challenger's, so another player could press it in the fight and lose control. Not inlined: other_challenge+spot's
    /// twin skips it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShutsSpot() => true;
}
