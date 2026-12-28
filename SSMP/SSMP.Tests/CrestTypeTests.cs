using System.Collections.Generic;
using System.Linq;
using SSMP.Internals;
using SSMP.Logging;
using Xunit;

namespace SSMP.Tests;

/// <summary>
/// (coop) A crest SSMP does not know (the Sea of Sorrow's Seafarer was one until it got its own types): FromInternal
/// threw out of the wearer's own attack, out of the crest change and out of the connect handler, whose rest (BossRule's
/// connect among it) never ran.
/// </summary>
[Collection(AddsLogger.Name)]
public class CrestTypeTests {
    private sealed class Lines : ILogger {
        public readonly List<string> Warned = [];
        public void Info(string message) { }
        public void Message(string message) { }
        public void Debug(string message) { }
        public void Warn(string message) => Warned.Add(message);
        public void Error(string message) { }
    }

    [Fact]
    public void An_unknown_crest_counts_as_the_Hunter() =>
        Assert.Equal(CrestType.Hunter, CrestTypeExt.FromInternal("No Such Crest"));

    // counted as the Hunter, its copies swung the Hunter's slashes
    [Theory]
    [InlineData("Seafarer")]
    [InlineData("Seafarer_v2")]
    public void The_Seafarers_crests_are_their_own(string name) {
        var crest = CrestTypeExt.FromInternal(name);
        Assert.Equal(name, crest.ToInternal());
        Assert.False(crest.IsHunter());
    }

    [Fact]
    public void Each_unknown_name_is_logged_once() {
        var lines = new Lines();
        Logger.AddLogger(lines);
        foreach (var name in new[] { "Logged A", "Logged A", "Logged B", "Logged A", "Reaper" }) {
            CrestTypeExt.FromInternal(name);
        }

        Assert.Equal(1, lines.Warned.Count(line => line.Contains("Logged A")));
        Assert.Equal(1, lines.Warned.Count(line => line.Contains("Logged B")));
        Assert.DoesNotContain(lines.Warned, line => line.Contains("Reaper"));
    }

    [Fact]
    public void Every_known_crest_keeps_its_own_name() {
        foreach (var crest in System.Enum.GetValues<CrestType>()) {
            Assert.Equal(crest, CrestTypeExt.FromInternal(crest.ToInternal()));
        }
    }
}

/// <summary>(coop) The tests that add a logger run by themselves, after the others: every test shares the one list, and an
/// add while another test logs throws in either.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class AddsLogger {
    public const string Name = "Adds a logger";
}
