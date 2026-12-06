using System.Collections.Generic;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6 mini PC opt-204) HealthManager.Die is hooked once for every enemy copy, and each call goes to the
/// component that owns the health manager (its original's or its copy's). Each HealthManagerComponent made its own
/// MonoMod hook as its copy was made and undid it as it went: 25 to 30 ms of each Bone_18 entry for its 10 copies
/// (HandleComponents), and every Die in the room ran through one detour per copy.
/// </summary>
internal static class SharedDie {
    /// <summary>Whether Die is hooked once for all copies (false: one hook per component, as before).</summary>
    internal static bool Shares() => true;

    /// <summary>The component that owns this health manager, or null: the game's own Die runs.</summary>
    internal static T? Owner<T>(IReadOnlyDictionary<int, T> byManager, int managerId) where T : class =>
        byManager.TryGetValue(managerId, out var component) ? component : null;
}
