using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace BossRule;

/// <summary>
/// A player's earlier sessions: each launch zips the log the last one left, a crash's among them, and keeps the last few.
/// </summary>
internal static class OldLogs {
    internal const int Kept = 5;

    /// <summary>
    /// Zips LogOutput.log into OldLogs beside it, named by when that session ended, then deletes it. Throws, with the log
    /// as it was, when it can't be read whole (a second copy of the game still writes it): the zip's BepInEx.cfg has
    /// AppendLog on, so this session's lines then follow the old ones and none are lost.
    /// </summary>
    internal static void Keep(string bepInEx) {
        var log = Path.Combine(bepInEx, "LogOutput.log");
        if (!File.Exists(log)) return;
        var folder = Path.Combine(bepInEx, "OldLogs");
        var ended = File.GetLastWriteTime(log).ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);
        using (var from = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.Read)) {
            Directory.CreateDirectory(folder);
            using var zip = new ZipArchive(File.Create(Path.Combine(folder, $"LogOutput {ended}.zip")), ZipArchiveMode.Create);
            using var to = zip.CreateEntry("LogOutput.log").Open();
            from.CopyTo(to);
        }

        File.Delete(log);
        foreach (var old in Directory.GetFiles(folder, "LogOutput *.zip").OrderByDescending(f => f, StringComparer.Ordinal).Skip(Kept))
            File.Delete(old);
    }
}
