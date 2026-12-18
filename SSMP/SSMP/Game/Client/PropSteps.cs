using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 sounds A) The scene host's hits on a hanging prop are given to it in the other games one per physics step,
/// at least <see cref="Gap"/> apart.
/// The game's HitRigidbody2D ignores a hit when a body of its group (a pole's Chain Links) was hit in the same physics
/// step. The scene host's game took two hits on one pole in two steps; both sent hits reached another game in one frame
/// and were given there at once, so the second was ignored: Greymoor_05's pole hit sound missing 1 of 2 in the friend's
/// game (runs 2026-12-09_132635-sweep-pair2 and 143454-sweep, NOTES 1871). And the game plays a clip again only after its
/// same-clip limit (AudioEventManager, Audio.AudioEventFrequencyLimit): given one step apart, two hits that drew the same
/// clip played it once there (the proof's fix runs). That limit counts down in a frame's Update, so the gap counts from
/// the frame after a given hit (Tick): a game held 0.5 s gave the second hit the next frame, its unscaled time 0.56 s on,
/// before the limit had counted (the together strike's fix runs, 2026-12-10). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class PropSteps {
    /// <summary>A queue holds this many waiting hits at most; one more is dropped.</summary>
    public const int Most = 32;

    /// <summary>Seconds at least from the frame after a given hit to the next (frames' unscaled time): past the game's
    /// same-clip limit,
    /// under 0.052 s (run 132635's scene host played breakable_pole_hit_1 twice that far apart).</summary>
    public const double Gap = 0.06;

    /// <summary>The switch prop_hits' twin mode skips: each sent hit given at once, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Spaces() => true;
}

/// <summary>Items given one per physics step (its Time.fixedTime) and <see cref="PropSteps.Gap"/> after the frame that
/// followed the last given one (frames' unscaled time, through Tick), in the order they came.</summary>
internal sealed class StepQueue<T> {
    private readonly Queue<T> _waiting = new();
    private double _last = double.NegativeInfinity, _lastAt = double.NegativeInfinity;

    // the first later frame's time after a given hit; NaN until Tick sees it
    private double _countFrom = double.NegativeInfinity;

    /// <summary>Each frame while hits wait, and the frame after one is given: that frame's unscaled time.</summary>
    public void Tick(double now) {
        if (double.IsNaN(_countFrom) && now > _lastAt) _countFrom = now;
    }

    /// <summary>Whether a frame since the last given hit was seen (Tick may stop).</summary>
    public bool Stamped => !double.IsNaN(_countFrom);

    /// <summary>How many wait.</summary>
    public int Count => _waiting.Count;

    /// <summary>An item that came at this step and time: true when it is given now (none waits, none was given this
    /// step or within the gap); otherwise it waits (or, with <see cref="PropSteps.Most"/> waiting, is dropped).</summary>
    public bool Offer(T item, double step, double now) {
        if (_waiting.Count == 0 && Due(step, now)) {
            (_last, _lastAt, _countFrom) = (step, now, double.NaN);
            return true;
        }

        if (_waiting.Count < PropSteps.Most) _waiting.Enqueue(item);
        return false;
    }

    /// <summary>The next waiting item, when this step is later than the last given's and the gap has passed.</summary>
    public bool Next(double step, double now, out T item) {
        if (_waiting.Count == 0 || !Due(step, now)) {
            item = default!;
            return false;
        }

        (_last, _lastAt, _countFrom) = (step, now, double.NaN);
        item = _waiting.Dequeue();
        return true;
    }

    // NaN (no frame since the last given hit yet) is never due
    private bool Due(double step, double now) => step > _last && now - _countFrom >= PropSteps.Gap;
}
