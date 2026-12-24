using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7) A copy's delayed AudioPlayerOneShotSingle or AudioPlayerOneShot ends with its state, as the game's does:
/// the game plays it from the action's OnUpdate, so a state left before the delay never plays it, while the copy's wait,
/// a coroutine, played on (the Widow's SlamString 4 left early: up to two extra spinner_silk_multi_strike in the friend's
/// game, Hits' boss sweep 2026-12-08_155509).
/// </summary>
internal static class DelayedOneShots {
    /// <summary>Not inlined: oneshot_cut's twin skips it, which gives false (the wait plays on, as before 0.7).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EndWithState() => true;

    /// <summary>Not inlined: probe_slam_reenter's twin skips it, which gives false (a re-entry's first waits play on).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EndWithReentry() => true;

    /// <summary>
    /// (0.7 sounds B, NOTES 2725) Whether a delayed one-shot the copy played at <paramref name="playedAt"/> (unscaled
    /// seconds; negative: not played) is stopped as the scene host's leave of its state comes at
    /// <paramref name="leftAt"/>, not by FINISHED: it played within one lag (half <paramref name="roundTrip"/>), one
    /// <paramref name="sendInterval"/> and the copy's <paramref name="frame"/> before. SSMP sends every 17 ms off Unity's
    /// frames, so a leave can come a send and a frame after the copy played: at no lag the Widow's SlamString 4, left in
    /// the host's game just before its spinner_silk_multi_strike, played on in the friend's (0.7 sounds A, the project's ruling on Sounds B's trace; in place after plan2's Widow block, 2026-12-12_142554). The round trip is in
    /// whole milliseconds and may read 0 on one PC; with no client the send interval is 0 too, a frame's window.
    /// The copy's wait runs on its own clock from the state's entry, which came one lag after the host's, so a leave
    /// the host made before the sound was due comes after the copy played it: the Fourth Chorus stunned in Swipe R
    /// before its chorus_hand_attack_horizontal, which the friend's copy played 27 ms before the stun came (friend first,
    /// lag 50, a test PC's 2026-12-11_182114-sweep). A leave the host made after it played comes over a lag after.
    /// </summary>
    public static bool CutAtExit(float playedAt, float leftAt, float roundTrip, float sendInterval, float frame) =>
        playedAt >= 0f && leftAt - playedAt < roundTrip / 2f + sendInterval + frame && CutsLate();

    /// <summary>Not inlined: oneshot_cut's late twin (oneshot_cut+late) skips it, which gives false: a played sound plays
    /// on past its state's leave, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CutsLate() => true;

    /// <summary>
    /// (0.7.1 sounds B, NOTES 3198) Whether the state's own actions end it by FINISHED, at <paramref name="finishes"/>
    /// (seconds from its entry), before a one-shot's <paramref name="delay"/>: the scene host never plays it, so the
    /// copy's wait doesn't run out past that FINISHED. The Crawfather's Chain Attack Start ends 0.05 s in, by its
    /// animation's trigger; its bell_bench_stuck_underneath_chain_break is due at 0.3 s.
    /// </summary>
    public static bool EndsBefore(IEnumerable<float> finishes, float delay) =>
        finishes.Any(at => at < delay) && CutsEarly();

    /// <summary>Not inlined: the twin skips it, which gives false (such a wait plays on, as before 0.7.1).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CutsEarly() => true;

    /// <summary>
    /// (0.7 sounds B, NOTES 2113) Each delayed one-shot action's pending wait on the copy. The scene host's game plays
    /// the action from its OnUpdate after the delay, restarted by each entry of its state, so a state entered again
    /// before the delay plays it once, from the second entry. The copy's wait for each entry is a coroutine, which a
    /// re-entry of the same state (no other state name between) did not end: the Widow's SlamString 4 entered twice
    /// 0.13 s apart played four strikes in the friend's game, two in the host's (a test PC's 2026-12-10_203955).
    /// A second wait for one action gives back the first, to be stopped. Unity-free, so SSMP.Tests tests it.
    /// </summary>
    public sealed class Restarts<T> where T : class {
        private readonly ConditionalWeakTable<object, StrongBox<T>> _pending = new();

        /// <summary>The action's wait before this one, to stop, or null (none, or EndWithReentry is off).</summary>
        public T? Restart(object action, T wait) {
            T? before = null;
            if (_pending.TryGetValue(action, out var box)) {
                before = box.Value;
                box.Value = wait;
            } else {
                _pending.Add(action, new StrongBox<T>(wait));
            }

            return EndWithReentry() ? before : null;
        }
    }

}
