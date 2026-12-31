using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Save;

/// <summary>(0.7.1 hits) The loadout in the game's PlayerData, read and put on.</summary>
internal static partial class Loadout {
    /// <summary>Whether a friend's loadout is kept; slots_kept's twin skips it: nothing sent, nothing put on, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Keeps() => true;

    internal static readonly HarmonyLib.AccessTools.FieldRef<ToolCrest, ToolCrest> PreviousVersion =
        HarmonyLib.AccessTools.FieldRefAccess<ToolCrest, ToolCrest>("previousVersion");

    /// <summary>What this player wears now, and what is left in its tools, encoded.</summary>
    public static (byte[] Slots, byte[] Uses) Read() {
        var pd = PlayerData.instance;
        return (Encode(
            pd.ToolEquips.Enumerate().Where(p => p.Value.Slots != null)
                .ToDictionary(p => p.Key, p => p.Value.Slots.Select(Of).ToList()),
            pd.ExtraToolEquips.Enumerate().ToDictionary(p => p.Key, p => Of(p.Value))
        ), KeepsUses()
            ? EncodeUses(ToolItemManager.GetUnlockedTools().Where(t => Left(t) != Full(t)).ToDictionary(t => t.name, Left))
            : []);
    }

    /// <summary>
    /// (0.7.4) One number for all <see cref="Read"/> reads: the slots, what is left in each tool, and what "full" goes by
    /// (the pouch upgrades; the worn crest, with the Shell Satchel in it or not). Read makes 8 KB with every tool, five times
    /// a second; this next to nothing.
    /// </summary>
    public static long Mark() {
        var pd = PlayerData.instance;
        var mark = Mix(pd.ToolPouchUpgrades, Hash(pd.CurrentCrestID));
        foreach (var (name, crest) in pd.ToolEquips.Enumerate()) {
            mark = Mix(mark, Hash(name));
            if (crest.Slots == null) continue;
            foreach (var slot in crest.Slots) mark = With(mark, slot);
        }

        foreach (var (name, slot) in pd.ExtraToolEquips.Enumerate()) mark = With(Mix(mark, Hash(name)), slot);
        foreach (var (name, tool) in pd.Tools.Enumerate()) {
            mark = Mix(Mix(mark, Hash(name)), tool.AmountLeft);
            mark = Mix(mark, (tool.IsUnlocked ? 1 : 0) + (tool.IsHidden ? 2 : 0));
        }

        foreach (var (name, liquid) in pd.ToolLiquids.Enumerate()) {
            mark = Mix(Mix(Mix(mark, Hash(name)), liquid.RefillsLeft), liquid.UsedExtra ? 1 : 0);
        }

        return mark;

        static int Hash(string? text) => text?.GetHashCode() ?? 0;
        static long With(long mark, ToolCrestsData.SlotData slot) => Mix(Mix(mark, Hash(slot.EquippedTool)), slot.IsUnlocked ? 1 : 0);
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
        var (crests, floating, uses) = Decode(kept);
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
        // (0.7.4) after the slots: with the Shell Satchel worn a tool holds more. The unlocks above filled every tool
        if (!KeepsUses()) return;
        foreach (var tool in ToolItemManager.GetUnlockedTools()) {
            SetLeft(tool, Back(uses.TryGetValue(tool.name, out var left) ? left : null, Full(tool)));
        }
    }

    /// <summary>
    /// (0.7.4) Whether a friend's used tools stay used over a rejoin; slots_kept+uses skips it: every rejoin fills them.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool KeepsUses() => true;

    /// <summary>What is left in a tool by the save itself, not by a memory's own count (PlayerData.GetToolData).</summary>
    private static Uses Left(ToolItem tool) {
        var liquid = tool is ToolItemStatesLiquid ? PlayerData.instance.ToolLiquids.GetData(tool.name) : default;
        return new Uses(PlayerData.instance.Tools.GetData(tool.name).AmountLeft, liquid.RefillsLeft, liquid.UsedExtra);
    }

    private static Uses Full(ToolItem tool) =>
        new(ToolItemManager.GetToolStorageAmount(tool), (tool as ToolItemStatesLiquid)?.RefillsMax ?? 0, false);

    private static void SetLeft(ToolItem tool, Uses left) {
        var pd = PlayerData.instance;
        var data = pd.Tools.GetData(tool.name);
        data.AmountLeft = left.Left;
        pd.Tools.SetData(tool.name, data);
        if (tool is not ToolItemStatesLiquid) return;
        var liquid = pd.ToolLiquids.GetData(tool.name);
        (liquid.RefillsLeft, liquid.UsedExtra) = (left.Refills, left.Broken);
        pd.ToolLiquids.SetData(tool.name, liquid);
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
