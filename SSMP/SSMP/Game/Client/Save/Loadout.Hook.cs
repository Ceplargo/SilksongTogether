using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Save;

/// <summary>(0.7.1 hits) The loadout in the game's PlayerData, read and put on.</summary>
internal static partial class Loadout {
    /// <summary>Whether a friend's loadout is kept; slots_kept's twin skips it: nothing sent, nothing put on, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Keeps() => true;

    private static readonly HarmonyLib.AccessTools.FieldRef<ToolCrest, ToolCrest> PreviousVersion =
        HarmonyLib.AccessTools.FieldRefAccess<ToolCrest, ToolCrest>("previousVersion");

    /// <summary>What this player wears now, encoded.</summary>
    public static byte[] Read() {
        var pd = PlayerData.instance;
        return Encode(
            pd.ToolEquips.Enumerate().Where(p => p.Value.Slots != null)
                .ToDictionary(p => p.Key, p => p.Value.Slots.Select(Of).ToList()),
            pd.ExtraToolEquips.Enumerate().ToDictionary(p => p.Key, p => Of(p.Value))
        );
    }

    /// <summary>
    /// Every crest's slots as its unlock makes them and no floating tool, before a join's values: a join accepted from
    /// inside another game would bring that game's opened slots into the host's world.
    /// </summary>
    public static void StartFresh() {
        var pd = PlayerData.instance;
        foreach (var crest in ToolItemManager.GetAllCrests()) {
            var data = pd.ToolEquips.GetData(crest.name);
            if (data.Slots == null) continue;
            data.Slots = crest.Slots.Select(s => new ToolCrestsData.SlotData { IsUnlocked = !s.IsLocked }).ToList();
            pd.ToolEquips.SetData(crest.name, data);
        }

        pd.ExtraToolEquips = new FloatingCrestSlotsData();
        pd.IsCurrentCrestTemp = false;
    }

    /// <summary>
    /// Put a kept loadout on, after the join's crests and tools: an unlock makes a crest's slots new. A crest the host
    /// upgraded meanwhile takes over the slots of the one before it, as the game's upgrade does (ToolCrest.Unlock).
    /// </summary>
    public static void PutOn(byte[] kept) {
        var pd = PlayerData.instance;
        var (crests, floating) = Decode(kept);
        foreach (var crest in ToolItemManager.GetAllCrests()) {
            var from = crest;
            while (from != null && !crests.ContainsKey(from.name)) from = PreviousVersion(from);
            var data = pd.ToolEquips.GetData(crest.name);
            // the crest a game starts with is owned with no slot list until something is worn in it
            if (from == null || data.Slots == null && !data.IsUnlocked) continue;
            var now = crest.Slots.Select((s, i) => i < (data.Slots?.Count ?? 0) ? Of(data.Slots![i]) : new Slot("", !s.IsLocked)).ToList();
            data.Slots = Fit(crests[from.name], now, (tool, i) => Owned(tool) is { } item && item.Type == crest.Slots[i].Type)
                .Select(ToGame).ToList();
            pd.ToolEquips.SetData(crest.name, data);
        }

        foreach (var (name, slot) in floating) {
            pd.ExtraToolEquips.SetData(name, ToGame(Owned(slot.Tool) == null ? slot with { Tool = "" } : slot));
        }

        ToolItemManager.RefreshEquippedState();
    }

    /// <summary>
    /// (0.7.2, NOTES 3247) A worn crest the host upgraded while this friend was away gives way to its newest version, as
    /// the game's own upgrade moves who wears it (ToolCrest.Unlock): the old one is no longer in the crest list.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // slots_kept's upgrade twin skips it
    public static void WearsNewest() {
        var worn = PlayerData.instance.CurrentCrestID;
        while (ToolItemManager.GetAllCrests().FirstOrDefault(c => c.IsUnlocked && PreviousVersion(c)?.name == worn) is { } next) {
            worn = next.name;
        }

        if (worn != PlayerData.instance.CurrentCrestID) ToolItemManager.SetEquippedCrest(worn);
    }

    private static ToolItem? Owned(string tool) {
        var item = tool.Length == 0 ? null : ToolItemManager.GetToolByName(tool);
        return item != null && item.IsUnlockedNotHidden ? item : null;
    }

    private static Slot Of(ToolCrestsData.SlotData slot) => new(slot.EquippedTool ?? "", slot.IsUnlocked);

    private static ToolCrestsData.SlotData ToGame(Slot slot) => new() { EquippedTool = slot.Tool, IsUnlocked = slot.Open };
}
