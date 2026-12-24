using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class TurnLogTests {
    [Fact]
    public void Keeps_only_the_named_copies_and_none_while_unnamed() {
        TurnLog.Names = "";
        Assert.False(TurnLog.Logs("Coral Judge (3)"));
        TurnLog.Names = "Coral Judge";
        Assert.True(TurnLog.Logs("Coral Judge (3)"));
        Assert.False(TurnLog.Logs("Coral Bomb"));
        TurnLog.Names = "";
    }

    [Fact]
    public void Keeps_the_latest_lines_each_with_its_time() {
        for (var i = 0; i < TurnLog.Max + 5; i++) TurnLog.Add(i + .5, $"x{i}");
        var lines = TurnLog.Recent.Split('\n');
        Assert.Equal(TurnLog.Max, lines.Length);
        Assert.Equal("5.500 x5", lines[0]);
        Assert.Equal($"{TurnLog.Max + 4}.500 x{TurnLog.Max + 4}", lines[^1]);
    }
}
