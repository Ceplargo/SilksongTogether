using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

public class AckLossTests {
    // the numbers judged lost by an ack picture: the newest number that came, and every other one that did
    private static List<int> Lost(int ack, params int[] came) {
        var field = new bool[64];
        foreach (var n in came) field[ack - 1 - n] = true;
        return Enumerable.Range(AckLoss.From(field), System.Math.Max(0, 64 - AckLoss.From(field)))
            .Where(i => !field[i]).Select(i => ack - 1 - i).Where(n => n >= 90).OrderBy(n => n).ToList();
    }

    [Fact]
    public void An_update_is_lost_once_three_later_ones_came() =>
        Assert.Equal([97], Lost(100, 90, 91, 92, 93, 94, 95, 96, 98, 99));

    [Fact]
    public void Two_later_ones_are_not_enough() =>
        Assert.Empty(Lost(99, 90, 91, 92, 93, 94, 95, 96, 98));

    [Fact]
    public void Two_lost_in_a_row_are_judged_together() =>
        Assert.Equal([95, 96], Lost(99, 90, 91, 92, 93, 94, 97, 98));

    [Fact]
    public void Nothing_is_lost_before_anything_came() =>
        Assert.Equal(64, AckLoss.From(new bool[64]));

    // A link as the suites' lag 50: an update each 17 ms both ways, 25 ms each way. One update is lost; the sender's
    // wait until it knows, by the acks or else by the timer (200 ms, RttTracker's floor, read as each update is sent).
    [Fact]
    public void A_lost_update_is_known_well_before_the_timer() {
        const int every = 17, way = 25, lost = 10, timer = 200;
        var known = 0;
        for (var now = lost * every; known == 0; now++) {
            if (now % every != 0) continue;
            if (now - lost * every > timer) known = now;
            // the other side's update that reaches the sender now left 25 ms ago, with what had reached it by then
            var newest = (now - way - way) / every;
            if (newest <= lost) continue;
            var field = new bool[64];
            for (var i = 0; i < 64; i++) field[i] = newest - 1 - i >= 0 && newest - 1 - i != lost;
            if (newest - 1 - lost >= AckLoss.From(field)) known = now;
        }

        Assert.InRange(known - lost * every, 50, 130);
    }

    // Steam resends by itself: no reliability manager is made for it, and only one judges an update lost
    [Fact]
    public void Steam_never_judges() {
        foreach (var file in new[] { "SteamEncryptedTransport.cs", "SteamEncryptedTransportClient.cs" }) {
            Assert.Contains("RequiresReliability => false;", Source("Transport", "SteamP2P", file));
        }

        var manager = Source("UpdateManager.cs");
        var made = manager.Split("new ReliabilityManager<");
        Assert.Equal(3, made.Length);
        Assert.All(made.Take(2), before => Assert.Contains("if (RequiresReliability", before[^160..]));
    }

    private static string Source(params string[] path) => File.ReadAllText(
        Path.Combine([Path.GetDirectoryName(Here())!, "..", "SSMP", "Networking", .. path]));

    private static string Here([CallerFilePath] string path = "") => path;
}
