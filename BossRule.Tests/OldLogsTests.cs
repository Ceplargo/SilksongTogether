using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>What the players' logs look like at a launch: the session before is zipped, this one starts fresh.</summary>
public sealed class OldLogsTests : IDisposable {
    private readonly string _root = Directory.CreateTempSubdirectory("oldlogs").FullName;
    private string Log => Path.Combine(_root, "LogOutput.log");
    private string[] Zips => Directory.Exists(Path.Combine(_root, "OldLogs"))
        ? Directory.GetFiles(Path.Combine(_root, "OldLogs")).Order(StringComparer.Ordinal).ToArray() : [];

    public void Dispose() => Directory.Delete(_root, true);

    private void Session(string words, DateTime ended) {
        File.WriteAllText(Log, words);
        File.SetLastWriteTime(Log, ended);
    }

    private static string Words(string zip) {
        using var archive = ZipFile.OpenRead(zip);
        using var reader = new StreamReader(Assert.Single(archive.Entries).Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void TheSessionBeforeIsZippedAndItsLogGone() {
        Session("a crash's last line", new DateTime(2026, 12, 24, 21, 5, 9));
        OldLogs.Keep(_root);
        Assert.False(File.Exists(Log));
        var zip = Assert.Single(Zips);
        Assert.Equal("LogOutput 2026-12-24 21-05-09.zip", Path.GetFileName(zip));
        Assert.Equal("a crash's last line", Words(zip));
    }

    [Fact]
    public void OnlyTheLastFiveStay() {
        for (var day = 1; day <= 7; day++) {
            Session($"day {day}", new DateTime(2026, 12, day));
            OldLogs.Keep(_root);
        }

        Assert.Equal(["day 3", "day 4", "day 5", "day 6", "day 7"], Zips.Select(Words));
    }

    [Fact]
    public void AFirstLaunchHasNothingToKeep() {
        OldLogs.Keep(_root);
        Assert.Empty(Zips);
    }

    [Fact]
    public void ALogAnotherGameStillWritesStays() {
        Session("the other game's", new DateTime(2026, 12, 24));
        using (new FileStream(Log, FileMode.Append, FileAccess.Write, FileShare.Read))
            Assert.ThrowsAny<IOException>(() => OldLogs.Keep(_root));
        Assert.Equal("the other game's", File.ReadAllText(Log));
        Assert.Empty(Zips);
    }
}
