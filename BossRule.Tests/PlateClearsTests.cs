using System.Collections.Generic;
using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7 sounds A, NOTES 1721) known differences, 2026-11-17: when one player steps on a Hunter's March trap plate, the
// other screen's plate came back up about 4 s later, with its rise sound, while that player still stood on it: its Wait
// For Hero Clear measures its own game's hero only.
public class PlateClearsTests {
    [Fact]
    public void Only_a_trap_plates_wait_for_the_hero_to_clear_it_is_ruled() {
        Assert.True(PlateClears.InState("Control", "Wait For Hero Clear"));
        Assert.True(PlateClears.IsPlate("Hunter Trap Plate (4)"));
        Assert.True(PlateClears.IsPlate("Hunter Trap Plate"));
        Assert.False(PlateClears.InState("Control", "Reset Timer"));
        Assert.False(PlateClears.InState("FSM", "Wait For Hero Clear"));
        Assert.False(PlateClears.IsPlate("Bone Worm"));
        Assert.False(PlateClears.InState(null, null));
        Assert.False(PlateClears.IsPlate(null));
    }

    [Theory]
    [InlineData(9f, new[] { 0.5f }, 0.5f)] // the other player still on the plate: it stays down here too
    [InlineData(9f, new[] { 7f, 2f }, 2f)] // the nearest of several
    [InlineData(1f, new[] { 9f }, 1f)] // this game's own hero on it, as in the game alone
    [InlineData(9f, new float[0], 9f)] // alone in the room: as in the game alone
    public void The_plate_measures_the_nearest_player(float own, float[] others, float nearest) =>
        Assert.Equal(nearest, PlateClears.Nearest(own, new List<float>(others)));
}
