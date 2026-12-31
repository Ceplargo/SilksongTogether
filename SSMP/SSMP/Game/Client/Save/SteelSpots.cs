using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Save.Complex;

namespace SSMP.Game.Client.Save;

/// <summary>
/// (0.7.4) The three rooms the wish Steel Sentinel asks for, and which are found. The game draws them at random as a save
/// is made (PlayerData.SetupExistingPlayerData), so each player had three of their own and a find counted for its finder
/// alone. The host's three are everyone's: they travel as an item container's entries, each room with its IsSeen
/// (ComplexFieldSpecs). Free of Unity types; the game's side is SteelSpots.Hook.cs.
/// </summary>
internal static partial class SteelSpots {
    /// <summary>The PlayerData field.</summary>
    public const string FieldName = "SteelQuestSpots";

    private const int Count = 3;

    /// <summary>
    /// The rooms after an arrival. A join's list (<paramref name="snapshot"/>) takes the place of this game's own draw,
    /// its found marks too; a find only marks its room, and a room this game doesn't have changes nothing.
    /// </summary>
    public static List<(string Room, bool Seen)> Arrive(
        IReadOnlyList<(string Room, bool Seen)> own, bool snapshot, IReadOnlyList<EntryChange> changes
    ) {
        if (!snapshot) {
            return own.Select(r => (r.Room, r.Seen || changes.Any(c => c.Entry == r.Room && c.Value != 0))).ToList();
        }

        return changes.Count == Count ? changes.Select(c => (c.Entry, c.Value != 0)).ToList() : own.ToList();
    }
}
