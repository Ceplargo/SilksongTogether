using BossRule;
using Xunit;

namespace BossRule.Tests;

// 0.7.4 (NOTES 4418): in the Mist a Wraith's copy took the hero of a game that does not run the room, and never let go.
public class WraithGrabTests {
    [Theory]
    [InlineData("Wraith(Clone)", true)]  // Dust_Maze_01's own
    [InlineData("Wraith(Clone)(Clone)", true)]  // one the maze made
    [InlineData("Wraith (1)(Clone)", true)]
    [InlineData("Gloomfly(Clone)", false)]  // held its own way (FlyGrabs)
    [InlineData("Clam Goomba (5)(Clone)", false)]
    [InlineData("Swamp Barnacle(Clone)", false)]
    [InlineData("Wraithlike(Clone)", false)]
    public void Only_a_wraiths_copy_leaves_the_hero(string copy, bool leaves) => Assert.Equal(leaves, WraithGrab.Is(copy));
}
