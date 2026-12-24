using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.4) A copy's SpawnObjectFromGlobalPoolDelay replay waits the scene host's delay, and stopped when the host's
/// FSM left the state. A state of delayed spawns alone (the Widow's Slams Outer: 8 slashes, each 0 to 0.25 s after
/// entry) finishes on its last spawn, so in the host's game the last slash and the state's exit come in one frame; the
/// copy's wait, a frame late at most, then lost the race to the exit now and then, and that slash, a hurt box 2.5 s on the
/// floor, never came in the other game (1 to 4 of about 55 her fight; NOTES 542, the 3c A runs 2026-11-20). As the state
/// is left, a spawn not yet made whose delay was up, give or take <see cref="Tolerance"/>, is made then. Unity-free, so it
/// is tested without the game.
/// </summary>
internal static class DelaySpawns {
    /// <summary>Seconds: the copy's wait a frame late, and the exit's packet a little earlier than the spawn's.</summary>
    public const float Tolerance = 0.1f;

    /// <summary>(coop, 0.7.1 hits) Whether a delayed spawn in this scene (the original's) is sent as the scene host's game makes it, not as
    /// its state starts. A dying Cogwork Dancer leaves Stun Stagger a frame after it started, before its Stun Effect's
    /// 0.02 s were up; the word of that came too late, so the other game made the effect, whose freeze stopped time there
    /// for 0.25 s at every dancer's death, and the killing slash lived on and struck the gate (NOTES 3028).</summary>
    public static bool SentWhenMade(string? room) => room == "Cog_Dancers_boss";

    /// <summary>Whether a copy's delayed spawn is made as the scene host's state is left.</summary>
    public static bool AtExit(bool spawned, float elapsed, float delay) =>
        !spawned && elapsed + Tolerance >= delay && SpawnsAtExit();

    /// <summary>(coop, 0.6) The replay's elapsed seconds at the exit, on the real clock: the copy's game time can stand
    /// still while its frames run (time scale 0 from a freeze frame), and the host's exit then found a due slash under a
    /// game-time elapsed of 0.012 s and dropped it (widow_slams, gate 2026-12-02_174853, round 2 plan2). The host's state
    /// runs on its own clock; the copy's real clock since the replay is what has passed of it.</summary>
    public static float Elapsed(float gameElapsed, float realElapsed) => UsesRealClock() ? realElapsed : gameElapsed;

    /// <summary>(0.6) Not inlined: widow_slams' frozen twin (widow_slams+frozen) skips it, which gives false: the game's
    /// time, as before 0.6.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool UsesRealClock() => true;

    /// <summary>(coop, 0.7 sounds B) Whether a copy's delayed spawns run out their waits past the scene host's exit:
    /// the state was left only by FINISHED (<paramref name="eventsToNext"/>: the events of its transitions, global ones
    /// included, that lead to the host's next state), which comes once every action is done, so every spawn was made in
    /// the host's game. A late replay lost the rest at the exit: the friend got Slams Outer's 8 spawns 0.277 s after the
    /// host entered it and the exit to Scream End about 0.05 s later; 3 slashes came, 5 never (widow_slams, lag 50,
    /// test PC round 5, 2026-12-08).</summary>
    public static bool RunsOutPastExit(IEnumerable<string?> eventsToNext) {
        var events = eventsToNext.ToList();
        return events.Count > 0 && events.All(e => e == "FINISHED") && FinishedRunsOut();
    }

    /// <summary>(coop, 0.7 hits) Whether a copy's delayed actions run out their waits past an exit the copy learnt by a
    /// skip: the state's own transitions (<paramref name="ownEvents"/>) are FINISHED alone, and the copy's new state is
    /// reached from it by the FSM's own transitions and is no global transition's target (<paramref name="reachedByOwn"/>).
    /// The scene host then left it by FINISHED, every spawn made. The copy learns the host's state once an update, so a
    /// short state is often never sent: the friend's copy went from Slams Outer straight to Evade 1, from Slams R to
    /// Evade 1, and RunsOutPastExit found no transition to it and cut the waits (a slash missing in 1 of 6 Widow rows at
    /// lag 50, friend first, Hits' prints 2026-12-10; Sounds B's page x, run 073151).</summary>
    public static bool RunsOutPastSkip(IEnumerable<string?> ownEvents, bool reachedByOwn) {
        var events = ownEvents.ToList();
        return reachedByOwn && events.Count > 0 && events.All(e => e == "FINISHED") && SkipsRunOut() && FinishedRunsOut();
    }

    /// <summary>(0.7 hits) Not inlined: widow_slams' skipped twin (widow_slams+skipped) skips it, which gives false: a
    /// skip cuts the waits, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SkipsRunOut() => true;

    /// <summary>(0.7) Not inlined: widow_slams' late twin (widow_slams+late) skips it, which gives false: the exit cuts
    /// the waits, as before 0.7.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FinishedRunsOut() => true;

    /// <summary>Not inlined: widow_slams' twin skips it, which gives false (the spawn dropped at the exit, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SpawnsAtExit() => true;
}
