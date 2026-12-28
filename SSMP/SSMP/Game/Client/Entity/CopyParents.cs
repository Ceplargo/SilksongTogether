using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.3) What a machine on a copy's child finds above the copy. SSMP makes a copy at the scene's root, so the
/// Pirate Captain's talks, whose own machines run in every game, found no arena above him (GetParent, GetGrandparent): in
/// the other games the camera places and blockers of his last fight never changed with his talk, and the town's battle
/// never ended. A listed boss's copy gives its original's parents. The other copies stay as they were. Unity-free, so
/// SSMP.Tests compiles it; the hooks are CopyParents.Hook.cs.
/// </summary>
internal static partial class CopyParents {
    private static readonly HashSet<string> Bosses = ["Bay Pirate Boss"];

    /// <summary>Whether a copy of the enemy of this name (null: no copy) gives its original's parents.</summary>
    internal static bool Finds(string? original) => original != null && Bosses.Contains(original) && FindsStage();

    /// <summary>Not inlined: a twin skips it, which gives false (a copy has no parent).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool FindsStage() => true;
}
