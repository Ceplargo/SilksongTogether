using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using SSMP.Logging;
using SSMP.Networking.Packet.Update;

namespace SSMP.Networking;

/// <summary>
/// Manages packet reliability by detecting lost packets and triggering resends.
/// Uses RttTracker for RTT-based loss detection.
/// (coop, 0.7.1 K2) The acks tell of a lost packet first (<see cref="AckLoss"/>); the RTT limit is the fallback.
/// </summary>
internal class ReliabilityManager<TOutgoing, TPacketId>(
    UpdateManager<TOutgoing, TPacketId> updateManager,
    RttTracker rttTracker
)
    where TOutgoing : UpdatePacket<TPacketId>, new()
    where TPacketId : Enum {
    private readonly ConcurrentDictionary<ushort, TrackedPacket> _sentPackets = new();

    /// <summary>(coop) How long a packet judged lost is kept for a late ack.</summary>
    private const int LateAckMs = 60000;

    /// <summary>(coop, print only) Packets judged lost by the acks, by the RTT limit, and acked after all; and those
    /// received after a later one, with the most later ones.</summary>
    private int _byAcks;
    private int _byTimer;
    private int _late;
    private int _swapped;
    private int _swappedMost;
    private int _logged;
    private long _logAt;

    /// <summary>
    /// Records that a packet was sent for reliability tracking.
    /// </summary>
    public void OnSendPacket(ushort sequence, TOutgoing packet) =>
        _sentPackets[sequence] = new TrackedPacket { Packet = packet };

    /// <summary>
    /// (coop, 0.7.1 K2) Notes the packets an ack picture shows as lost; the next send judges them.
    /// </summary>
    public void OnAckField(ushort ack, ulong ackField) {
        for (var i = AckLoss.From(ackField); i < ConnectionManager.AckSize; i++) {
            if ((ackField >> i & 1) == 0 && _sentPackets.TryGetValue((ushort) (ack - 1 - i), out var tracked)) tracked.Missed = true;
        }
    }

    /// <summary>(coop, print only) A packet came after that many later ones.</summary>
    public void OnSwapped(int later) {
        if (later == 0) return;
        _swapped++;
        _swappedMost = System.Math.Max(_swappedMost, later);
    }

    /// <summary>
    /// Records that an ACK was received, removing the packet from tracking.
    /// </summary>
    public void OnAckReceived(ushort sequence) {
        // (coop, ResendRules.Flat) one judged lost and acked late: what it carried need not go again
        if (_sentPackets.TryRemove(sequence, out var tracked) && tracked.Lost) {
            _late++;
            updateManager.OnLateAck(tracked.Packet);
        }
    }

    /// <summary>
    /// Checks all sent packets for those the acks show as lost, or exceeding maximum expected RTT.
    /// Marks them as lost and resends reliable data if needed.
    /// (coop, 0.7.1 K2) Called as an update is about to be built, so the resends go in that one.
    /// </summary>
    public void CheckForLostPackets() {
        var maxExpectedRtt = rttTracker.MaximumExpectedRtt;
        long currentTimestamp = Stopwatch.GetTimestamp();

        foreach (var (key, tracked) in _sentPackets) {
            long elapsedTicks = currentTimestamp - tracked.Timestamp;
            long elapsedMs = elapsedTicks * 1000 / Stopwatch.Frequency;

            if (tracked.Lost) {
                // kept for good, each one cost a look at every send (this runs under the update manager's lock)
                if (elapsedMs > LateAckMs) _sentPackets.TryRemove(key, out _);
                continue;
            }

            if (!tracked.Missed && elapsedMs <= maxExpectedRtt) {
                continue;
            }

            tracked.Lost = true;
            if (tracked.Missed) _byAcks++;
            else _byTimer++;
            // (coop, 0.7.3) still tracked: a late answer measures the ping, so a slow link's limit can rise to it; the send
            // rate leaves it out, or one second without answers slowed the sending for 20 s (NOTES 3797)
            rttTracker.OnLost(key);
            if (tracked.Packet.ContainsReliableData) {
                updateManager.ResendReliableData(tracked.Packet);
            }
        }

        LogLosses(currentTimestamp);
    }

    /// <summary>(coop, print only) The totals, at most once every 10 s while they grow.</summary>
    private void LogLosses(long now) {
        var all = _byAcks + _byTimer + _late + _swapped;
        if (all == _logged || now < _logAt) return;
        _logged = all;
        _logAt = now + 10 * Stopwatch.Frequency;
        Logger.Info($"(coop) {typeof(TOutgoing).Name}s lost: {_byAcks} known by the acks, {_byTimer} by the timer, " +
                    $"{_late} of them came after all; received after a later one: {_swapped}, after at most {_swappedMost}");
    }

    /// <summary>
    /// Tracks a sent packet with its stopwatch and lost status.
    /// </summary>
    private class TrackedPacket {
        public TOutgoing Packet { get; init; } = null!;
        public long Timestamp { get; } = Stopwatch.GetTimestamp();
        public bool Lost { get; set; }

        /// <summary>(coop, 0.7.1 K2) The acks show it as lost.</summary>
        public volatile bool Missed;
    }
}
