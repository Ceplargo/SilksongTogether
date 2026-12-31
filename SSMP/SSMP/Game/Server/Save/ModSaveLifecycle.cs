using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SSMP.Game.Server.Save;

/// <summary>
/// Rules for the mod save file (user[slot].modsav) that sits next to a hosted save slot. Kept free of Unity types so
/// it can be tested without the game.
/// </summary>
internal static class ModSaveLifecycle {
    /// <summary>
    /// A host save with less play time than this is a new game, so a mod save next to it belongs to an old game.
    /// </summary>
    private const float NewGamePlayTimeSeconds = 60f;

    /// <summary>
    /// How far the mod save's recorded play time may run ahead of its slot's. The game writes the slot after the mod
    /// save is written, so a crash or a failed write in between leaves the slot one autosave (3 minutes) behind; an
    /// earlier game in the slot is hours apart.
    /// </summary>
    private const float AheadOfSlotSeconds = 600f;

    /// <summary>
    /// Whether the slot's mod save belongs to an earlier game in the same slot and should be set aside.
    /// </summary>
    /// <param name="recordedPlayTimeSeconds">The host's play time the mod save recorded when it was written; null in
    /// mod saves written before it was recorded.</param>
    /// <param name="hostPlayTimeSeconds">The play time of the host's loaded save.</param>
    public static bool ShouldArchive(float? recordedPlayTimeSeconds, float hostPlayTimeSeconds) =>
        recordedPlayTimeSeconds is { } recorded
            ? hostPlayTimeSeconds + AheadOfSlotSeconds < recorded
            : hostPlayTimeSeconds < NewGamePlayTimeSeconds;

    /// <summary>
    /// (coop, 0.7.4) What the game draws at random once for each save and never changes, as one text; null when any of it
    /// is not drawn. It tells a later save in the same slot from the one a mod save was written with.
    /// </summary>
    public static string? Draws(int[]? berries, int[]? grubs, IEnumerable<string>? rooms) {
        var names = rooms?.OrderBy(name => name, StringComparer.Ordinal).ToList();
        return berries is { Length: > 0 } && grubs is { Length: > 0 } && names is { Count: > 0 }
            ? $"{string.Join(",", berries)}|{string.Join(",", grubs)}|{string.Join(",", names)}"
            : null;
    }

    /// <summary>Whether a mod save was written with this save, by the draws; unknown ones are taken for the same.</summary>
    public static bool SameSave(string? recorded, string? own) => recorded == null || own == null || recorded == own;

    /// <summary>
    /// (coop, 0.7.4) Whether a mod save belongs to another save than the one loaded: by the draws, where both are known, else by
    /// the play time (<see cref="ShouldArchive"/>). With the same draws a save far behind is a backup put back, and the friends
    /// keep their progress, and the dead stay dead. Two saves in 648 draw alike.
    /// </summary>
    public static bool Anothers(string? recorded, string? own, float? recordedTime, float time) =>
        !SameSave(recorded, own) || ShouldArchive(recordedTime, time) && (recorded == null || own == null);

    /// <summary>
    /// The draws a mod save is written with: the save's own once its slot is known to have them (<paramref name="inSlot"/>, of
    /// the last save written), else what it had before.
    /// </summary>
    public static string? Recorded(string? own, string? inSlot, string? before) => own != null && own == inSlot ? own : before;

    /// <summary>(coop, 0.7.4) Moves a mod save out of its slot's way, never over an earlier one.</summary>
    /// <returns>Where it is now, or null when there was none.</returns>
    public static string? SetAside(string path, string reason, DateTime now) {
        if (!File.Exists(path)) return null;
        var kept = ArchivePath(path, reason, now, File.Exists);
        File.Move(path, kept);
        return kept;
    }

    /// <summary>
    /// The path to move a mod save to: "[path].[reason]-[yyyyMMddHHmmss]", with a counter when that is taken.
    /// </summary>
    /// <param name="modSavePath">The path of the mod save.</param>
    /// <param name="reason">Why it is moved, such as "old" or "unreadable".</param>
    /// <param name="now">The current time.</param>
    /// <param name="exists">Whether a file exists at a path.</param>
    public static string ArchivePath(string modSavePath, string reason, DateTime now, Func<string, bool> exists) {
        var path = $"{modSavePath}.{reason}-{now:yyyyMMddHHmmss}";
        var candidate = path;
        for (var count = 2; exists(candidate); count++) {
            candidate = $"{path}-{count}";
        }

        return candidate;
    }

    /// <summary>
    /// The global save data at host start: the host's loaded save, plus what only the mod save holds. The host's save
    /// wins: the host may have played on alone since the mod save was written, and a mod save from an older version
    /// lacks values that sync now. (coop, 0.3.21) World objects (hostOnly) come from the host's save alone: its game
    /// stores every arriving one, and it never keeps a semi-persistent one (a killed Pilgrim), which a mod save did.
    /// </summary>
    /// <param name="hostSave">The global save data from the host's loaded save.</param>
    /// <param name="modSave">The global save data from the mod save.</param>
    /// <param name="hostOnly">Whether a value is the host's save's alone (a world object's).</param>
    public static Dictionary<ushort, byte[]> MergeGlobalSaveData(
        Dictionary<ushort, byte[]> hostSave,
        Dictionary<ushort, byte[]> modSave,
        Func<ushort, bool> hostOnly
    ) {
        var merged = new Dictionary<ushort, byte[]>(hostSave);
        foreach (var (index, value) in modSave) {
            if (hostOnly(index)) continue;
            merged.TryAdd(index, value);
        }

        return merged;
    }

    /// <summary>
    /// The message refusing a change of the item sharing setting, or null when the change is allowed.
    /// </summary>
    /// <param name="locked">Whether the hosted save has fixed its item sharing value.</param>
    /// <param name="current">The current item sharing value.</param>
    /// <param name="requested">The requested item sharing value.</param>
    public static string? LockRefusal(bool locked, bool current, bool requested) =>
        locked && current != requested
            ? $"Item sharing is fixed for this save ({(current ? "on" : "off")}). For a new save, change ItemSharing "
              + "in ssmp\\modsettings.json before hosting."
            : null;
}
