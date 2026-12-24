namespace SSMP.Game.Client.Entity;

internal static class ScaleRefresh {
    // A lost unreliable turn needs another current snapshot even while the native stands still.
    public static bool Due(float now, float last) => now - last >= 0.1f && KeepsScaleFresh();

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool KeepsScaleFresh() => true;

    /// <summary>(0.7.1, the Coral Judge's shield, NOTES 2895) Whether the facing goes in this frame: when due, and with
    /// every send of the enemy's hurt boxes. Those go again 0.05 s after a lost one, sooner than the facing by its own
    /// clock, so a shield raised in the frame she turned came back on her other side for up to 0.17 s.</summary>
    public static bool Goes(float now, float last, bool boxesSent) =>
        boxesSent && GoesWithBoxes() || Due(now, last);

    /// <summary>The switch judge_shield+turned skips: the facing goes by its own clock alone.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool GoesWithBoxes() => true;

    /// <summary>(0.7.1, NOTES 2896) The switch judge_shield+repeats skips: a turn goes in one send, as before
    /// (TurnRepeats).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool RepeatsTurns() => true;
}
