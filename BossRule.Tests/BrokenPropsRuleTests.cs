using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.1 world) A room's broken props, told to a player who comes in.</summary>
public class BrokenPropsRuleTests {
    [Fact]
    public void AnAnswerReadsBackAsItWasWritten() {
        var broken = new[] { ("pot (1)", 12.25f, -3.5f), ("a|b", 0f, 100.125f) };
        var read = BrokenPropsRule.Read(Assert.Single(BrokenPropsRule.Write("Ann", broken)));
        Assert.Equal("Ann", read!.Value.Asker);
        Assert.Equal(broken, read.Value.Broken);
    }

    [Fact]
    public void NothingBrokenStillAnswers() {
        var read = BrokenPropsRule.Read(Assert.Single(BrokenPropsRule.Write("Ann", [])));
        Assert.Equal("Ann", read!.Value.Asker);
        Assert.Empty(read.Value.Broken);
    }

    [Fact]
    public void AFullRoomGoesInShortMessagesAndLosesNone() {
        var broken = Enumerable.Range(0, 90).Select(i => ($"brk_barrel_long_name ({i})", i * 1.5f, 8f)).ToArray();
        var sent = BrokenPropsRule.Write("Ann", broken);
        Assert.True(sent.Count > 1);
        Assert.All(sent, s => Assert.True(s.Length <= BrokenPropsRule.Longest + 60));
        Assert.Equal(broken, sent.SelectMany(s => BrokenPropsRule.Read(s)!.Value.Broken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ann\tpot")]
    [InlineData("Ann\tx|1|pot")]
    public void AnythingElseReadsAsNothing(string text) => Assert.Null(BrokenPropsRule.Read(text));

    [Theory]
    [InlineData("pot", 10f, 0)]     // two of one name: the one that stood there
    [InlineData("pot", 10.8f, 1)]
    [InlineData("pot", 14f, -1)]    // none of its name near enough
    [InlineData("crate", 10f, 2)]   // another name in the same place
    [InlineData("jar", 10f, -1)]
    public void ASentPropIsTheOneOfItsNameThatStoodThere(string name, float x, int index) =>
        Assert.Equal(index, BrokenPropsRule.Pick([("pot", 10f, 5f), ("pot", 10.9f, 5f), ("crate", 10f, 5f)], (name, x, 5f)));
}
