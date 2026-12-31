using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SSMP.Util;

namespace SSMP.Game.Server.Save;

/// <summary>
/// (coop, 0.7.4, Steel Soul with friends) A Steel Soul save others have played in, opened without hosting it: the same
/// list of the dead counts, so a dead host doesn't live there again, and a death there ends no run while a friend lives.
/// </summary>
public static class SteelAlone {
    internal static Func<string?> AuthKey = () => null;

    /// <summary>
    /// Whether this slot's player is dead for good, and who else lives, by name; null in a save nobody else has played in.
    /// </summary>
    /// <param name="slot">The save slot.</param>
    public static (bool Dead, IReadOnlyList<string> Living)? Read(int slot) {
        if (AuthKey() is not { } own || Load(slot) is not { } file) return null;
        var names = file.Names ?? new();
        var others = SteelRun.Played(file.PlayerSaveData.Keys, names.Keys).Where(key => key != own).ToList();
        if (others.Count == 0) return null;
        var dead = new HashSet<string>(file.Dead ?? []);
        return (dead.Contains(own), SteelRun.Living(others, dead, names));
    }

    /// <summary>This slot's player died for good: kept at once.</summary>
    /// <param name="slot">The save slot.</param>
    public static void Die(int slot) {
        if (AuthKey() is not { } own || Load(slot) is not { } file) return;
        file.Dead ??= [];
        if (file.Dead.Contains(own)) return;
        file.Dead.Add(own);
        ModServerManager.Write(file, PathOf(slot));
        Logging.Logger.Info($"The player of slot {slot} is dead for good, with no server running");
    }

    /// <summary>
    /// A copy of the save and its mod save, from right before the run's end marks it dead: beside the mod save, as
    /// "user1.dat.run-over-[time]" and "user1.modsav.run-over-[time]".
    /// </summary>
    /// <param name="slot">The save slot.</param>
    /// <param name="done">Called once both are written, or could not be.</param>
    public static void KeepCopy(int slot, Action done) => Platform.Current.ReadSaveSlot(slot, bytes => {
        try {
            if (bytes != null) {
                Directory.CreateDirectory(FileUtil.GetConfigPath());
                var copy = ModSaveLifecycle.ArchivePath(Path.Combine(FileUtil.GetConfigPath(), $"user{slot}.dat"), "run-over",
                    DateTime.Now, File.Exists);
                File.WriteAllBytes(copy, bytes);
                if (ModServerManager.LoadModSave(PathOf(slot)) is { } file) {
                    file.Dead = SteelRun.BeforeTheLast(file.Dead);  // else the copy, put back, ends the run again at once
                    ModServerManager.Write(file, ModSaveLifecycle.ArchivePath(PathOf(slot), "run-over", DateTime.Now, File.Exists));
                }

                Logging.Logger.Info($"The run is over: the save as it was is kept at {copy}");
            }
        } catch (Exception e) {
            Logging.Logger.Error($"Could not keep a copy of the save before the run's end: {e}");
        }

        done();
    });

    private static string PathOf(int slot) => Path.Combine(FileUtil.GetConfigPath(), $"user{slot}.modsav");

    /// <summary>The slot's mod save, or null with none or one of an earlier game in this slot.</summary>
    private static ModSaveFile? Load(int slot) =>
        ModServerManager.LoadModSave(PathOf(slot)) is { } file &&
        !ModServerManager.OtherSaves(file) ? file : null;
}
