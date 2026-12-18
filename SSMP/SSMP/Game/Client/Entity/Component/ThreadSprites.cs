using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6 world A; Enemies B's thread hooks) A copy of a Black Thread enemy is an Instantiate of it, and its
/// BlackThreadState's Awake caches the sprites of every child, inactive ones too (tk2dSprites, tk2dSpriteRenderers, and
/// the colours beside them): the original's copied corpse among them, beside the corpse the copy's own EnemyDeathEffects
/// just made. SSMP then destroys the copied corpse (Entity.DestroyManagedChildren), so the copy's cache keeps a destroyed
/// sprite, and every loop over it threw there: FirstThreadedSetUp at the copy's Start (its corpse never got the
/// BLACKTHREAD keyword), SetBlackThreadAmount at a late entry's ShowThreaded (Dock_04's Tar Slugs, NOTES 1275). The
/// destroyed entries go from the four index-aligned arrays together. Unity-free, so it is tested without the game.
/// </summary>
internal static class ThreadSprites {
    /// <summary>The indices to keep, given whether each cached sprite is alive; null when all are (nothing to change).
    /// </summary>
    public static int[]? Kept(IReadOnlyList<bool> alive) {
        var kept = new List<int>(alive.Count);
        for (var i = 0; i < alive.Count; i++) {
            if (alive[i]) kept.Add(i);
        }

        return kept.Count == alive.Count ? null : kept.ToArray();
    }

    /// <summary>The items at the kept indices, in order.</summary>
    public static T[] Pick<T>(T[] items, int[] kept) {
        var picked = new T[kept.Length];
        for (var i = 0; i < kept.Length; i++) picked[i] = items[kept[i]];
        return picked;
    }

    /// <summary>Not inlined: a twin skips it, which gives false (the copy keeps its destroyed sprites and throws, as
    /// before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool DropsDestroyedSprites() => true;
}
