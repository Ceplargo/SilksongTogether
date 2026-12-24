using System.Collections.Generic;
using System.Globalization;

namespace SSMP.Game.Client.Entity;

/// <summary>(coop, 0.7.1, print only; NOTES 2896: the Coral Judge's shield on her old side with no packet lost) What set
/// the facing of the copies whose name holds <see cref="Names"/>: each facing this game got and each change made
/// elsewhere, the latest <see cref="Max"/> kept. Off while Names is empty; a probe sets it (CoopQA setstatic) and reads
/// <see cref="Recent"/> (probe_rare_boxes, PROBE_TURNLOG).</summary>
internal static class TurnLog {
    public const int Max = 12000;  // a minute and more of three copies sent or applied 20 times a second each
    public static string Names = "";
    private static readonly Queue<string> Kept = new();

    public static string Recent => string.Join("\n", Kept);

    public static bool Logs(string name) => Names.Length > 0 && name.Contains(Names);

    /// <summary>Seconds since 1970 (UTC), the clock of CoopQA's hit log.</summary>
    public static double Now() => (System.DateTime.UtcNow - System.DateTime.UnixEpoch).TotalSeconds;

    /// <summary>t: seconds since 1970 (UTC), the clock of CoopQA's hit log.</summary>
    public static void Add(double t, string line) {
        if (Kept.Count >= Max) Kept.Dequeue();
        Kept.Enqueue(t.ToString("F3", CultureInfo.InvariantCulture) + " " + line);
    }
}
