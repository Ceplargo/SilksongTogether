using System.Collections.Generic;
using SSMP.Game;
using SSMP.Internals;
using SSMP.Networking.Packet.Data;

namespace SSMP.Networking;

/// <summary>
/// (coop, 0.7.3) Each player's last sent team, skin, crest and targetable. A change goes once; when its packet is lost,
/// the kinds it carried go again with their newest values, so an old one never lands after a newer.
/// </summary>
/// <typeparam name="TKey">Whose settings: a player, or the receiver's own.</typeparam>
internal sealed class LatestSettings<TKey> where TKey : notnull {
    /// <summary>The values of a change, null for the kinds it doesn't carry.</summary>
    public readonly record struct Change(Team? Team, byte? Skin, CrestType? Crest, bool? Targetable);

    private readonly Dictionary<TKey, Change> _last = new();

    /// <summary>A change goes out.</summary>
    public void Note(TKey key, Change change) {
        _last.TryGetValue(key, out var was);
        _last[key] = new Change(change.Team ?? was.Team, change.Skin ?? was.Skin, change.Crest ?? was.Crest,
            change.Targetable ?? was.Targetable);
    }

    /// <summary>What to send again for a lost change of these kinds.</summary>
    public Change Again(TKey key, ISet<PlayerSettingUpdateType> lost) {
        _last.TryGetValue(key, out var last);
        return new Change(
            lost.Contains(PlayerSettingUpdateType.Team) ? last.Team : null,
            lost.Contains(PlayerSettingUpdateType.Skin) ? last.Skin : null,
            lost.Contains(PlayerSettingUpdateType.Crest) ? last.Crest : null,
            lost.Contains(PlayerSettingUpdateType.Targetable) ? last.Targetable : null
        );
    }

    /// <summary>A new connection.</summary>
    public void Clear() => _last.Clear();
}
