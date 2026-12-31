using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using MonoMod.RuntimeDetour;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Game.Client.Save;

/// <summary>(0.7.4) The opened crest slots in the game's PlayerData and its inventory.</summary>
internal static partial class OpenSlots {
    /// <summary>Whether a slot opens for everyone; open_slots' twin skips it: each player's own, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool Shares() => true;

    /// <summary>The crests' member the game's data has no field for, for TypedEntries.</summary>
    public static readonly IReadOnlyDictionary<string, Delegate> Computed =
        new Dictionary<string, Delegate> { [Member] = (Func<ToolCrestsData.Data, int>) Of };

    private static Hook? _unlockHook;

    /// <summary>Slots known to be open for a crest this player gets later: its unlock makes its slots new.</summary>
    public static void Register() {
        try {
            _unlockHook ??= new Hook(typeof(ToolCrest).GetMethod(nameof(ToolCrest.Unlock))!, (Action<ToolCrest> orig, ToolCrest self) => {
                var open = Of(self.SaveData);
                orig(self);
                if (open != 0) OpenOn(self, open);
            });
        } catch (Exception e) {
            Logger.Error($"Could not hook a crest's unlock, one got later comes with its slots shut until the next join:\n{e}");
        }
    }

    /// <summary>A crest's opened slots, a bit each.</summary>
    public static int Of(ToolCrestsData.Data crest) {
        var open = 0;
        for (var i = 0; i < (crest.Slots?.Count ?? 0) && i < 31 && Shares(); i++) {
            if (crest.Slots![i].IsUnlocked) open |= 1 << i;
        }

        return open;
    }

    /// <summary>The slots of a crest that only a locket opens, a bit each.</summary>
    public static int LockedSlots(string crest) =>
        ToolItemManager.GetCrestByName(crest) is { } found
            ? found.Slots.Select((slot, i) => slot.IsLocked ? 1 << i : 0).Sum()
            : 0;

    /// <summary>The first version of a crest.</summary>
    public static string Family(string crest) {
        var first = ToolItemManager.GetCrestByName(crest);
        while (first != null && Loadout.PreviousVersion(first) is { } before && before) first = before;
        return first != null ? first.name : crest;
    }

    /// <summary>Open a crest's slots, and those of its later versions this player has: an upgrade took them over before.</summary>
    public static void Open(string crest, int slots) {
        if (!Shares()) return;
        foreach (var other in ToolItemManager.GetAllCrests()) {
            var version = other;
            while (version && version.name != crest) version = Loadout.PreviousVersion(version);
            if (version && (other.name == crest || other.IsUnlocked)) OpenOn(other, slots);
        }
    }

    private static void OpenOn(ToolCrest crest, int slots) {
        var data = crest.SaveData;
        data.Slots ??= [];
        for (var i = 0; i < crest.Slots.Length; i++) {
            if (i >= data.Slots.Count) data.Slots.Add(new ToolCrestsData.SlotData { IsUnlocked = !crest.Slots[i].IsLocked });
            if ((slots & 1 << i) == 0) continue;
            var slot = data.Slots[i];
            slot.IsUnlocked = true;
            data.Slots[i] = slot;
        }

        crest.SaveData = data;
    }

    /// <summary>
    /// Slots arrived: an open inventory shows them, and a hold on one that is open now ends before it takes a locket.
    /// </summary>
    public static void Show() {
        InventoryItemToolManager? manager = null;
        foreach (var slot in Object.FindObjectsByType<InventoryToolCrestSlot>(FindObjectsSortMode.None)) {
            if (!slot.IsLocked) slot.TryCancelUnlockHold();
            manager = slot.manager;
        }

        if (manager) manager!.RefreshTools();
    }

    /// <summary>A friend's loadout that can't be read.</summary>
    public static void Unread(Exception e) =>
        Logger.Error($"(coop) A friend's crest slots can't be read, so theirs are not opened for everyone:\n{e}");

    /// <summary>The host's first start on 0.7.4 (<see cref="JoinOnce"/>), before its crests and lockets are read.</summary>
    /// <param name="marks">The host's OwnScenes list.</param>
    /// <param name="friends">The stored friends' loadouts.</param>
    public static void JoinOldSave(List<string> marks, IReadOnlyCollection<byte[]> friends) {
        if (!Shares()) return;
        var pd = PlayerData.instance;
        var host = pd.ToolEquips.Enumerate().ToDictionary(p => p.Key, p => Of(p.Value) & LockedSlots(p.Key));
        var others = Readable(friends, kept => Loadout.Decode(kept).Crests.ToDictionary(p => p.Key,
            p => p.Value.Select((slot, i) => slot.Open ? 1 << i : 0).Sum() & LockedSlots(p.Key)), Unread);
        if (JoinOnce(marks, others.Prepend(host), Family) is not { } joined) return;

        foreach (var (crest, slots) in joined.Open) Open(crest, slots);
        if (joined.Back > 0) {
            var lockets = pd.Collectables.GetData(Locket);
            lockets.Amount += joined.Back;
            pd.Collectables.SetData(Locket, lockets);
        }

        Logger.Info($"(coop) {joined.Open.Count} crests' slots of {friends.Count} friends and the host are open for everyone now, {joined.Back} lockets given back");
    }
}
