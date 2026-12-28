using System;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace SSMP.Networking;

/// <summary>
/// Tracks round-trip times (RTT) for sent packets using exponential moving average.
/// Provides adaptive RTT measurements for reliability and congestion management.
/// </summary>
/// <param name="clock">(coop) The time in ms, for the tests; else the PC's.</param>
internal sealed class RttTracker(Func<long>? clock = null) {
    private readonly Func<long> _nowMs = clock ?? (() => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency);

    /// <summary>
    /// Initial connection timeout in milliseconds before first ACK is received.
    /// </summary>
    private const int InitialConnectionTimeout = 5000;

    /// <summary>
    /// Minimum RTT threshold in milliseconds.
    /// </summary>
    private const int MinRttThreshold = 200;

    /// <summary>
    /// Maximum RTT threshold in milliseconds.
    /// </summary>
    private const int MaxRttThreshold = 1000;

    /// <summary>
    /// EMA smoothing factor (0.1 = 10% of new sample, 90% of existing average).
    /// </summary>
    private const float RttSmoothingFactor = 0.1f;

    /// <summary>
    /// Loss detection multiplier (2x RTT).
    /// </summary>
    private const int LossDetectionMultiplier = 2;

    /// <summary>
    /// Dictionary tracking packets by sequence number with the time each was sent (ms), and whether it was judged lost.
    /// </summary>
    private readonly ConcurrentDictionary<ushort, (long Sent, bool Lost)> _trackedPackets = new();

    /// <summary>
    /// Indicates whether the first acknowledgment has been received.
    /// </summary>
    private bool _firstAckReceived;

    /// <summary>
    /// Gets the current smoothed round-trip time in milliseconds.
    /// Uses exponential moving average for stable measurements.
    /// </summary>
    public float AverageRtt { get; private set; }

    /// <summary>
    /// (coop, 0.7.3) The same average without the answers to updates already judged lost: what the send rate goes by.
    /// </summary>
    public float SteadyRtt { get; private set; }

    /// <summary>(coop, 0.7.3) An update was judged lost: its late answer still measures the ping (AverageRtt, and with it the
    /// limit), but tells nothing of how fast to send.</summary>
    public void OnLost(ushort sequence) {
        if (_trackedPackets.TryGetValue(sequence, out var one)) _trackedPackets.TryUpdate(sequence, (one.Sent, true), one);
    }

    /// <summary>
    /// Gets the adaptive timeout threshold for packet loss detection.
    /// Returns 2× average RTT, clamped between 200-1000ms after first ACK,
    /// or 5000ms during initial connection phase.
    /// </summary>
    public int MaximumExpectedRtt {
        get {
            if (!_firstAckReceived)
                return InitialConnectionTimeout;

            // Adaptive timeout: 2×RTT, clamped to reasonable bounds
            var adaptiveTimeout = (int) System.Math.Ceiling(AverageRtt * LossDetectionMultiplier);
            return System.Math.Clamp(adaptiveTimeout, MinRttThreshold, MaxRttThreshold);
        }
    }

    /// <summary>
    /// Maximum number of packets to track before starting cleanup.
    /// Cleanup removes the oldest expected sequence on each send.
    /// </summary>
    private const int MaxTrackedPackets = 128;

    /// <summary>
    /// Begins tracking round-trip time for a packet with the given sequence number.
    /// </summary>
    /// <param name="sequence">The packet sequence number to track.</param>
    public void OnSendPacket(ushort sequence) {
        _trackedPackets[sequence] = (_nowMs(), false);

        // (coop, 0.7.3) Remove the oldest if too many are tracked: the ones lost for good stay until then. It was an
        // arbitrary one, which could be one still to be answered.
        if (_trackedPackets.Count > MaxTrackedPackets) {
            var oldest = sequence;
            var at = long.MaxValue;
            foreach (var (key, (sent, _)) in _trackedPackets) {
                if (sent < at) (oldest, at) = (key, sent);
            }

            _trackedPackets.TryRemove(oldest, out _);
        }
    }

    /// <summary>
    /// Records acknowledgment receipt and updates RTT statistics.
    /// </summary>
    /// <param name="sequence">The acknowledged packet sequence number.</param>
    public void OnAckReceived(ushort sequence) {
        if (!_trackedPackets.TryRemove(sequence, out var one))
            return;

        _firstAckReceived = true;
        
        var rtt = _nowMs() - one.Sent;
        AverageRtt = Averaged(AverageRtt, rtt);
        if (!one.Lost) SteadyRtt = Averaged(SteadyRtt, rtt);
    }

    /// <summary>
    /// Updates the smoothed RTT using exponential moving average.
    /// Formula: SRTT = (1 - α) × SRTT + α × RTT, where α = 0.1
    /// </summary>
    private static float Averaged(float average, long measuredRtt) => average == 0
        ? measuredRtt
        : average + (measuredRtt - average) * RttSmoothingFactor;
    
    /// <summary>
    /// Resets the RTT tracker to its initial state.
    /// Clears all tracked packets and resets RTT statistics.
    /// </summary>
    public void Reset() {
        _trackedPackets.Clear();
        _firstAckReceived = false;
        AverageRtt = 0;
        SteadyRtt = 0;
    }
}
