using System.Runtime.CompilerServices;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.7.1 K2) When an update counts as lost, read from the acks: the other side's picture of what it received
/// shows <see cref="Later"/> later updates came and this one did not. The timer alone (RttTracker.MaximumExpectedRtt,
/// never under 200 ms) brought a lost message about 0.22 s late a try (NOTES 1637); it stays as the fallback for when
/// no ack comes. Steam resends by itself: no ReliabilityManager is made there, so this never runs.
/// </summary>
internal static class AckLoss {
    /// <summary>How many later updates must have come: 3, as TCP's fast resend, so that two updates the network swapped
    /// are not judged lost.</summary>
    public const int Later = 3;

    private const int Length = 64;  // ConnectionManager.AckSize

    /// <summary>The switch the twin skips (a skipped bool method returns false): the timer alone judges.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Judges() => true;

    /// <summary>
    /// The place in an update's ack field from which a number not received counts as lost: at least
    /// <see cref="Later"/> later ones came (the ack itself is one). The field's length, 64: none does.
    /// </summary>
    /// <param name="ackField">Bit i: whether the number (ack - 1 - i) came.</param>
    public static int From(ulong ackField) {
        if (!Judges()) return Length;
        var later = 1;
        for (var i = 0; i < Length; i++) {
            if (later >= Later) return i;
            if ((ackField >> i & 1) != 0) later++;
        }

        return Length;
    }
}
