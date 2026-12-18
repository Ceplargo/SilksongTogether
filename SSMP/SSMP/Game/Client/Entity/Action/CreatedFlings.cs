using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 sounds B, NOTES 2747) What an enemy's FSM creates and throws in one state: a dying Bloom Puncher's head
/// (Spawn Head: CreateObject, then FlingObject at a random speed and angle). SSMP sent the creation alone, so the
/// friend's head only dropped. (0.7 looks, NOTES 2783) And what it takes off itself and throws in one state: the dying
/// Phantom's pin and mask (Cross Slash and Death Explode: SetParent to nothing, then FlingObject), her own children, which
/// only dropped in the friend's game too. Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class CreatedFlings {
    /// <summary>
    /// Whether a FlingObject is sent: only one that throws what its own state created or took off its parent. A pool spawn is
    /// followed already (ThrownComponent), and an enemy that flings its own body moves as the scene host's.
    /// </summary>
    /// <param name="flung">The variable that holds what is thrown, null for the FSM's own object.</param>
    /// <param name="created">The variables the state's CreateObject actions store into.</param>
    /// <param name="detached">The variables the state's SetParent actions leave with no parent.</param>
    internal static bool Sends(string? flung, IEnumerable<string?> created, IEnumerable<string?> detached) =>
        !string.IsNullOrEmpty(flung) &&
        (created.Contains(flung) && Copies() || detached.Contains(flung) && CopiesDetached());

    /// <summary>Not inlined: puncher_head's twin skips it, which gives false (no throw goes to the other games).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Copies() => true;

    /// <summary>Not inlined: phantom_throws' twin skips it, which gives false (only what a state created goes out).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool CopiesDetached() => true;
}
