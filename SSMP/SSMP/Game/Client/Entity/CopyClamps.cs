using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.5 enemies A E7) A copy made at the scene's root and the game's ConstrainPosition on it. One that clamps in
/// local space read the copy's world place as if it were the original's place under its parent: Library_02's Song Reed
/// stands at x 86.10 under its wave (local x -1.74, inside its limit of 5), and the friend's copy, at the root, was held
/// at x 5.00, 81 units from the host's, in every run (NOTES 728). The copy's place comes from the host's original,
/// already clamped there, so such a clamp is switched off on the copy. A clamp in world space, or on a copy's child
/// (still under its own parent), reads the same in both games and stays. Unity-free, so it is tested without the game.
/// </summary>
internal static class CopyClamps {
    /// <summary>Whether a ConstrainPosition on a copy is switched off.</summary>
    public static bool Frees(bool isRootCopy, bool localSpace) => isRootCopy && localSpace && FreesLocalClamp();

    /// <summary>The switch the twin skips (a skipped bool method returns false): the copy keeps its clamp, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FreesLocalClamp() => true;
}
