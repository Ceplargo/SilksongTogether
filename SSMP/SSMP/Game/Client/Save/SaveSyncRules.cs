using System;
using System.Collections.Generic;
using System.Linq;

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
    /// (0.7.1 hits) Whether every sent update of this value is held for a rejoin, not only the last one: a change to add,
    /// or an item list's, which holds only what changed (with item sharing off its new totals). A later one does not
    /// stand in for it: a spent locket's went missing from the held ones, its opened slot did not.
    /// </summary>
    public static bool HoldsEvery(string name, bool delta) =>
        delta || Complex.ComplexFieldSpecs.All.ContainsKey(name);

    /// <summary>
    /// (coop, 0.6 test PC Task 3) Whether an arrived value's looks into the loaded rooms (FleaArrival, TollArrival,
    /// GrindleArrival, MelodyArrival, SaveChanges.HidePickupsKeptBy, and SaveManager's search for a switched-off enemy
    /// whose death arrived) run for it. The join's snapshot is applied at the main
    /// menu, where no room's objects are loaded, so those looks found nothing there; each searched every loaded object of
    /// its type, and with a long session's pool they took most of a reconnect's 6 to 8 s frame (TollArrival.Apply 18.7 s
    /// of a 19.7 s sync with 40,000 more pooled objects, 839 of 984 ms fresh: test PC opt-190). A live arrival, or a snapshot applied with a game room loaded, still looks.
    /// </summary>
    /// <param name="joining">Whether the value came with the join's snapshot (SaveManager.SetSaveWithData).</param>
    /// <param name="roomLoaded">Whether a game room is loaded (SaveManager.RoomLoaded): then the looks run anyway.</param>
    public static bool LooksIntoRooms(bool joining, bool roomLoaded) => !joining || roomLoaded || !JoinSkipsRoomLooks();

    /// <summary>
    /// (0.7.1, NOTES 2861) Whether an original enemy keeps the death this game's save holds as its copy takes its place:
    /// it is switched off before its PersistentItem.Start reads the save, so leaving the room saved it alive, and the
    /// player who came back alone met it again. Not a black thread roll, whose saved bool is no death.
    /// </summary>
    public static bool KeepsSavedDeath(bool? saved, bool enemy, bool blackThreadRoll) =>
        saved == true && enemy && !blackThreadRoll;

    /// <summary>
    /// (0.7, known-differences rows 91 and 107) Whether a loaded pickup kept by no PlayerData bool and no saved item goes
    /// away as another player's value arrives: it holds an item, and the item can't be got again now. The game checks
    /// this only as the pickup starts (CollectableItemPickup.CheckActivation): Aqueduct_07's and Under_16's map inspects
    /// hold the shared map, so after one player read one it stayed out on the other's screen until the room loaded.
    /// Not a pickup this player is taking or took here (taking: its pickup routine running, or its own save of the take
    /// set): its item can't be got again from 0.75 s into the routine, and putting it away there ended the routine before
    /// the hero got control back (the project's guard, NOTES 2344).
    /// (0.7.4, NOTES 4133 and 4074) A saved item of its own speaks for it only where save-data.json shares it (listed): the
    /// Grey Memento's and the Lodestone's, which a body drops, aren't.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool PutsAwayByItem(string? playerDataBool, bool persistent, bool listed, bool item, bool canGetMore,
        bool taking) =>
        string.IsNullOrEmpty(playerDataBool) && !(persistent && listed) && item && !canGetMore && !taking;

    /// <summary>
    /// (0.7.3 saves) The synced player values a join's snapshot leaves out: a friend's part of a mod save written before
    /// they were listed. A join accepted while playing starts them over, or the friend's own save would set them.
    /// </summary>
    public static IEnumerable<string> LeftOut(IEnumerable<string> synced, Func<string, bool> arrived) =>
        synced.Where(name => name != Loadout.FieldName && !arrived(name)); // the loadout has its own fresh start

    /// <summary>
    /// (0.7.3 saves) Whether a join accepted while playing leaves the save it was playing behind, as a join from the
    /// menu does (SaveManager.LeaveOwnWorld). Skipped (CoopQA skip) by own_world_join's twin.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool LeavesOwnWorld() => true;

    /// <summary>
    /// (0.7.3) Whether a join compiles the checks of the synced PlayerData fields (SaveManager.ChangedCheck). Once a
    /// run: every join did, and a join taken while playing did twice (LeaveOwnWorld), 2 to 8 s of one frame late in a
    /// long session.
    /// </summary>
    public static bool CompilesChecks(int made, int fields) => made != fields || !KeepsChecks();

    /// <summary>Skipped (CoopQA skip), every join compiles them again, as before.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool KeepsChecks() => true;

    /// <summary>Its twin's switch: skipped (CoopQA skip), the join's snapshot looks into the rooms again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool JoinSkipsRoomLooks() => true;

    /// <summary>
    /// (0.7.1 sounds A, the join freeze; NOTES 2999 and 3122) Whether an arrived player value puts away the loaded
    /// pickups it keeps (SaveChanges.HidePickupsKeptBy). Not for the join's snapshot, a room loaded or not: the join
    /// then loads the save's room (ClientManager.OnClientConnect, EnterGameFromMultiplayerMenu), whose pickups read the
    /// value as they start, and a pickup writes its value only as it is taken (CollectableItemPickup.SetPlayerDataBool),
    /// so the room left saves nothing of it. Each look searched every loaded pickup, once for each value that arrived
    /// set: part of the 2 to 3 s freeze of a join accepted while playing. A live arrival in a loaded room still looks.
    /// </summary>
    public static bool PutsAwayPickups(bool joining, bool roomLoaded) =>
        LooksIntoRooms(joining, roomLoaded) && !(joining && JoinSearchesOnce());

    /// <summary>
    /// (0.7.1 sounds A, the join freeze) Whether an arrived death on a switched-off enemy waits for the snapshot's end,
    /// where one search of every loaded object keeps them all (SaveManager.KeepArrivedDeaths), in place of one such
    /// search for each (about 8 ms each; 122 in the long runs' saves). The snapshot is applied in one frame, so the one
    /// search sees the same objects. A live arrival keeps its death at once.
    /// </summary>
    public static bool WaitsForSnapshotEnd(bool joining) => joining && JoinSearchesOnce();

    /// <summary>Its twin's switch: skipped (CoopQA skip), the join's snapshot searches for each value again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool JoinSearchesOnce() => true;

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
