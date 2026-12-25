using SSMP.Animation.Effects.Tools;
using Xunit;

namespace SSMP.Tests;

public class ToolsOutTests {
    [Fact]
    public void One_reads_back_as_it_was_told() {
        var info = ToolsOut.Info(true, false, 2, 31.25f, -4.5f);
        Assert.Equal(ToolsOut.Length, info.Length);
        Assert.Equal((2, 31.25f, -4.5f), ToolsOut.Read(info));
        Assert.Equal(new byte[] { 1, 0, 0, 0 }, info[..4]); // the throw's: pouch, wall, right, quick sling
        Assert.Equal(1, ToolsOut.Info(false, true, 1, 0f, 0f)[2]);
    }

    [Fact]
    public void Only_a_game_short_of_copies_makes_one() {
        Assert.True(ToolsOut.Missing(0, 1)); // it just came in
        Assert.True(ToolsOut.Missing(1, 2)); // it saw the newest thrown, not the one before
        Assert.False(ToolsOut.Missing(1, 1)); // told again, or there all along
        Assert.False(ToolsOut.Missing(3, 2));
    }
}
