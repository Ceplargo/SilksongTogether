using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.7.1) A rosary string's hits this game played from an arrived count, each owed one copy of the other player's swing
/// or pin that may still land: that copy is left out, so the string's beads fall at once and only once. A copy that never
/// lands (a pin's misses in 2 or 3 of 4 throws, and a world object's hit has none) is forgotten after <see cref="LastsS"/>.
/// </summary>
internal sealed class PaidHits {
    /// <summary>How long a paid hit's copy may take to land: the old wait was 0.5 s, and one past it paid twice.</summary>
    public const float LastsS = 1f;

    private readonly Queue<float> _ends = new();

    /// <summary>Each live string's paid hits, for the hit hook (GamePatcher): its RosaryCache the key.</summary>
    public static readonly ConditionalWeakTable<object, PaidHits> Strings = new();

    /// <summary>A hit played now from an arrived count.</summary>
    public void Paid(float now) => _ends.Enqueue(now + LastsS);

    /// <summary>Whether a hit landing now is left out: another player's copy (remote), of one already paid.</summary>
    public bool LeavesOut(bool remote, float now) {
        while (_ends.Count > 0 && _ends.Peek() < now) _ends.Dequeue();
        if (!remote || _ends.Count == 0 || !PaysOnce()) return false;
        _ends.Dequeue();
        return true;
    }

    /// <summary>Whether a count's rise was one hit that takes all a string has left (a Silk Spear, an explosion): played as
    /// one, with its one sound and shake. A rise that stops short of the last is hits close together.</summary>
    public static bool IsOneHit(int state, int value, int last) => value - state > 1 && value >= last;

    /// <summary>Whether an arrived count's hits are played at once (struck_world_hit+wait skips it: 0.5 s later, as
    /// before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PaysAtOnce() => true;

    /// <summary>Whether a paid hit's copy is left out (string_strikes' twin skips it).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PaysOnce() => true;
}
