using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class StageSpritesTests {
    private static readonly string?[] Bells = ["BB_flung_bells_0000_1", "BB_flung_bells_0001_2", "BB_flung_bells_0002_3"];

    [Theory]
    [InlineData("BoneBeast DropBell M2", "BB_flung_bells_0001_2", 1)]
    [InlineData("BoneBeast DropBell L", "BB_flung_bells_0002_3", 2)]
    [InlineData("BoneBeast DropBell R", "BB_flung_bells_0000_1", 0)]
    public void A_bell_sends_its_pictures_place_and_the_copy_shows_it(string name, string shown, int index) {
        // (0.7.1 looks) each game picked its own: 5 of 10 bells drawn in both games differed
        Assert.Equal((byte) index, StageSprites.Sent(name, Bells, shown));
        Assert.Equal(index, StageSprites.Shown(name, (byte) index, Bells.Length));
    }

    [Fact]
    public void Only_a_picked_picture_adds_a_byte_to_the_update() {
        // the flip's byte, as before, for every other stage object; bit 1 says a picture byte follows
        Assert.Equal(0, StageSprites.Flags(false, StageSprites.None));
        Assert.Equal(1, StageSprites.Flags(true, StageSprites.None));
        Assert.Equal(2, StageSprites.Flags(false, 0));
        Assert.Equal(3, StageSprites.Flags(true, 2));
        Assert.True(StageSprites.IsFlipped(3));
        Assert.False(StageSprites.IsFlipped(2));
        Assert.True(StageSprites.HasPick(2));
        Assert.False(StageSprites.HasPick(1));
    }

    [Fact]
    public void Another_object_or_an_unknown_picture_keeps_its_own() {
        Assert.Equal(StageSprites.None, StageSprites.Sent("Trapper Barb Trap (13)", Bells, "BB_flung_bells_0000_1"));
        Assert.Equal(StageSprites.None, StageSprites.Sent("BoneBeast DropBell M", Bells, "something else"));
        Assert.Equal(StageSprites.None, StageSprites.Sent("BoneBeast DropBell M", Bells, null));
        Assert.Null(StageSprites.Shown("BoneBeast DropBell M", StageSprites.None, Bells.Length));
        Assert.Null(StageSprites.Shown("BoneBeast DropBell M", 3, Bells.Length));
        Assert.Null(StageSprites.Shown("Trapper Barb Trap (13)", 1, Bells.Length));
    }
}
