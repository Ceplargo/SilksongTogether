using System;
using System.Collections.Generic;

namespace SSMP.Game.Client.Save;

/// <summary>
/// Decides whether a save value is shared by the group or kept per player. Kept free of Unity types so it can be
/// tested without the game.
/// </summary>
internal static class SaveSyncRules {
    /// <summary>
    /// Whether a save value is one shared value for the group (true) or kept per player (false).
    /// </summary>
    /// <param name="kind">The value's kind, or null for a value that save-data.json does not label.</param>
    /// <param name="legacyShared">Whether the value's legacy SyncType is Server; used when it has no kind.</param>
    /// <param name="itemSharing">Whether item sharing is on for this save.</param>
    public static bool IsShared(SaveKind? kind, bool legacyShared, bool itemSharing) => kind switch {
        SaveKind.Shared => true,
        SaveKind.Personal => false,
        SaveKind.Item => itemSharing,
        _ => legacyShared
    };

    /// <summary>
    /// (coop, 0.6 test PC Task 3) Whether an arrived value's looks into the loaded rooms (FleaArrival, TollArrival,
    /// GrindleArrival, MelodyArrival, SaveChanges.HidePickupsKeptBy) run for it. The join's snapshot is applied at the main
    /// menu, where no room's objects are loaded, so those looks found nothing there; each searched every loaded object of
    /// its type, and with a long session's pool they took most of a reconnect's 6 to 8 s frame (TollArrival.Apply 18.7 s
    /// of a 19.7 s sync with 40,000 more pooled objects, 839 of 984 ms fresh: test PC opt-190). A live arrival, or a snapshot applied with a game room loaded, still looks.
    /// </summary>
    /// <param name="joining">Whether the value came with the join's snapshot (SaveManager.SetSaveWithData).</param>
    /// <param name="roomLoaded">Whether a game room is loaded (SaveManager.RoomLoaded): then the looks run anyway.</param>
    public static bool LooksIntoRooms(bool joining, bool roomLoaded) => !joining || roomLoaded || !JoinSkipsRoomLooks();

    /// <summary>
    /// (0.7, known-differences rows 91 and 107) Whether a loaded pickup kept by no PlayerData bool and no saved item goes
    /// away as another player's value arrives: it holds an item, and the item can't be got again now. The game checks
    /// this only as the pickup starts (CollectableItemPickup.CheckActivation): Aqueduct_07's and Under_16's map inspects
    /// hold the shared map, so after one player read one it stayed out on the other's screen until the room loaded.
    /// Not a pickup this player is taking or took here (taking: its pickup routine running, or its own save of the take
    /// set): its item can't be got again from 0.75 s into the routine, and putting it away there ended the routine before
    /// the hero got control back (the project's guard, NOTES 2344).
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PutsAwayByItem(string? playerDataBool, bool persistent, bool item, bool canGetMore, bool taking) =>
        string.IsNullOrEmpty(playerDataBool) && !persistent && item && !canGetMore && !taking;

    /// <summary>Its twin's switch: skipped (CoopQA skip), the join's snapshot looks into the rooms again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool JoinSkipsRoomLooks() => true;

    /// <summary>
    /// (0.3.22, from the original SSMP's 4d7ca26) Apply each value of the save a joining player gets. A value whose
    /// apply throws is reported and skipped, so one bad value no longer stops the join before the game is entered.
    /// </summary>
    /// <param name="values">The save's values by index.</param>
    /// <param name="apply">Applies one value.</param>
    /// <param name="skipped">Told each value that threw, with its exception.</param>
    public static void ApplyEach(
        IEnumerable<KeyValuePair<ushort, byte[]>> values,
        Action<ushort, byte[]> apply,
        Action<ushort, Exception> skipped
    ) {
        foreach (var pair in values) {
            try {
                apply(pair.Key, pair.Value);
            } catch (Exception e) {
                skipped(pair.Key, e);
            }
        }
    }
}
