using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Save.Complex;

/// <summary>
/// The item containers that are shared, by PlayerData field name.
/// </summary>
internal static class ComplexFieldSpecs {
    /// <summary>A tool's mark that it was handed over.</summary>
    public const string Hidden = "IsHidden";

    /// <summary>
    /// Every shared item container and its shared members.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, ComplexFieldSpec> All = new[] {
        // (0.7.4) hidden: handed over (ToolItem.Lock), until the game gives it back (ToolItem.Unlock)
        Spec("Tools", ("IsUnlocked", MergeRule.Max), (Hidden, MergeRule.Last)),
        Spec("ToolEquips", ("IsUnlocked", MergeRule.Max), ("OpenSlots", MergeRule.Or)), // OpenSlots.Member
        Spec("Collectables", ("Amount", MergeRule.Add), ("AmountWhileHidden", MergeRule.Add)),
        Spec("Relics", ("IsCollected", MergeRule.Max), ("IsDeposited", MergeRule.Max)),
        Spec("MementosDeposited", ("IsDeposited", MergeRule.Max)),
        Spec("ReelbugsDeposited", ("IsDeposited", MergeRule.Max)),
        // (0.7.3) each player's own: which travel stops the player's boat and submarine know
        Spec("DiscoveredLocations", ("HasAppeared", MergeRule.Last), ("IsSeen", MergeRule.Last)),
        Spec("MateriumCollected", ("IsCollected", MergeRule.Max)),
        Spec(
            "QuestCompletionData",
            ("IsAccepted", MergeRule.Last),
            ("CompletedCount", MergeRule.Add),
            ("IsCompleted", MergeRule.Last),
            ("WasEverCompleted", MergeRule.Max)
        ),
        Spec("QuestRumourData", ("IsAccepted", MergeRule.Last)),
        Spec("EnemyJournalKillData", ("Kills", MergeRule.Add)),
        Spec(SteelSpots.FieldName, ("IsSeen", MergeRule.Max)) // (0.7.4) an array: its entries are the three rooms
    }.ToDictionary(spec => spec.FieldName);

    private static ComplexFieldSpec Spec(string fieldName, params (string Member, MergeRule Rule)[] members) =>
        new(fieldName, members.ToDictionary(member => member.Member, member => member.Rule));
}
