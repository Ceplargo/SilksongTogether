using SSMP.Game.Client.Entity.Component;
using Xunit;

// (0.5 enemies B, Ward_09) A copy's own saved death kept the friend's copy of a live arena enemy dead and off
public class CopySavesTests {
    [Fact]
    public void A_copy_ignores_its_saved_death() {
        Assert.True(CopySaves.Ignored());
    }

    // (0.7.3, Bay_Fort_04) A pirate in a hammock is not its wave's own child: its saved death outlived a friend's quit,
    // and the battle, fought again without it, never ended
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)] // an enemy of no battle keeps its saved death
    [InlineData(false, true, false)] // a death the game keeps for good stays
    public void An_enemy_anywhere_in_a_battles_wave_ignores_its_saved_death(bool semi, bool inWave, bool ignores) {
        Assert.Equal(ignores, CopySaves.IgnoredInWave(semi, inWave));
    }
}
