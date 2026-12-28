using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.6 test PC Task 4) The packet numbers this side received. The ack field reads the last <see cref="Kept"/>
/// of them from the update manager's list (<see cref="Add"/>). A resend (keyed by the number its data first went under)
/// is dropped when that packet came within the last <see cref="ResendKept"/> packets received (<see cref="Came"/>,
/// <see cref="Has"/>): with acks seconds late (net_backlog's storm under ackdelay, about 240 packets) the 64-back list
/// let each older resend be read again as new, the friend's game making each of the host's thrown objects many times
/// (opt-201: 93016 such resends in 20 s). Read and written under the update manager's lock.
/// </summary>
internal sealed class ReceivedWindow {
    /// <summary>How many numbers back from the latest the ack list keeps.</summary>
    public const int Kept = 64;

    /// <summary>(0.7.3) The latest number received while none was: the one before 0, the first number sent.</summary>
    public const ushort NoneYet = ushort.MaxValue;

    /// <summary>How many packets received back a resend's first packet is still known to have come.</summary>
    public const int ResendKept = 1024;

    /// <summary>By number: the count of packets received when it last came, 0 for none.</summary>
    private readonly long[] _came = new long[ushort.MaxValue + 1];

    /// <summary>(0.7.1 K2) By number: the count of packets received when a resend of its data was last taken, 0 for
    /// none.</summary>
    private readonly long[] _resent = new long[ushort.MaxValue + 1];

    /// <summary>Packets received.</summary>
    private long _count;

    /// <summary>Switch: whether a resend is known as come for <see cref="ResendKept"/> packets (false: only while its
    /// number is in the 64-back ack list, as before).</summary>
    public static bool KeepsResendsLonger() => true;

    /// <summary>A packet came under this number.</summary>
    public void Came(ushort sequence) => _came[sequence] = ++_count;

    /// <summary>
    /// Whether data first sent under this number came already: a resend of it is dropped. By the packets received since,
    /// not the number's distance, so a number from before the 16-bit wrap that did not come this time is not taken.
    /// </summary>
    /// <param name="received">The ack list (the switch's other side).</param>
    /// <param name="sequence">The resend's number.</param>
    public bool Has(List<ushort> received, ushort sequence) {
        if (!KeepsResendsLonger()) return received.Contains(sequence);
        return Recent(_came[sequence]) || CameResent(sequence);
    }

    private bool Recent(long at) => at != 0 && _count - at < ResendKept;

    /// <summary>
    /// (0.7.1 K2) A resend of the data first sent under this number was taken: another resend of it is dropped
    /// (<see cref="Has"/>), and the first packet's own reliable data too if it still comes (<see cref="CameResent"/>).
    /// </summary>
    public void TookResend(ushort sequence) => _resent[sequence] = _count;

    /// <summary>(0.7.1 K2) Whether a packet's reliable data was taken from a resend already: the packet was late, not
    /// lost.</summary>
    public bool CameResent(ushort sequence) => KnowsResent() && Recent(_resent[sequence]);

    /// <summary>The switch the late twin skips (a skipped bool method returns false): a resend leaves no mark.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KnowsResent() => true;

    /// <summary>When this number last came, as the count of packets received then; 0 for never.</summary>
    public long CameAt(ushort sequence) => _came[sequence];

    /// <summary>Packets received.</summary>
    public long Count => _count;

    /// <summary>Nothing received yet.</summary>
    public void Clear() {
        Array.Clear(_came, 0, _came.Length);
        Array.Clear(_resent, 0, _resent.Length);
        _count = 0;
    }

    /// <summary>A packet came under this number; the ack list's numbers more than <see cref="Kept"/> behind the latest go.</summary>
    /// <param name="received">The ack list.</param>
    /// <param name="sequence">The packet's number.</param>
    /// <param name="latest">The latest number received before this packet.</param>
    public static void Add(List<ushort> received, ushort sequence, ushort latest) {
        received.Add(sequence);

        // Prune sequences outside the window to prevent unbounded growth
        if (received.Count > Kept) {
            var threshold = (ushort) (latest - Kept);
            received.RemoveAll(seq => !IsGreater(seq, threshold) && seq != latest);
        }
    }

    /// <summary>
    /// Whether the first number is greater than the second, across the wrap-around (by inverse comparison when they
    /// are more than half the number space apart).
    /// </summary>
    public static bool IsGreater(ushort sequence1, ushort sequence2) {
        const ushort wrap = 32768;
        return (sequence1 > sequence2 && sequence1 - sequence2 <= wrap) ||
               (sequence1 < sequence2 && sequence2 - sequence1 > wrap);
    }
}
