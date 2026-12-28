using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.7.3, Bay_01) The friend was paid for an arena's enemies, which the game gives nobody anything for
public class WaveDropsTests {
    [Theory]
    [InlineData(true, false, true)]  // its wave started here and emptied the original
    [InlineData(false, false, false)]  // before its wave, in one that keeps its drops, or outside any: both are paid
    [InlineData(true, true, false)]  // once
    public void A_copy_is_emptied_once_the_game_has_emptied_its_original(bool original, bool copy, bool empties) {
        Assert.Equal(empties, WaveDrops.Empties(original, copy));
    }
}
