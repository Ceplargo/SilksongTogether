using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.4, Steel Soul with friends; the decision "2026-12-29 In Steel Soul with friends a death is for good") Whom a
/// player dead for good watches: one friend until they die or leave; a press of Attack changes to the next. Unity-free.
/// </summary>
internal static class WatchRule {
    /// <summary>living: the living players, in any order; next: Attack was pressed. Null with nobody left.</summary>
    public static ushort? Whom(ushort? now, IReadOnlyCollection<ushort> living, bool next) {
        if (living.Count == 0) return null;
        if (now is { } id && living.Contains(id) && !next) return id;
        var after = living.Where(p => p > now).ToList();  // none for null too
        return after.Count > 0 ? after.Min() : living.Min();
    }
}
