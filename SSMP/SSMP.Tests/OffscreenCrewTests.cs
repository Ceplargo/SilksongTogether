using SSMP.Game.Client.Entity;
using Xunit;

// (0.7.3, NOTES 3613) An airship's pirate stays while any player in the room is near it: the game's own measure, 2 screens
// across and 4 up and down past the edge of a screen, taken around each player
public class OffscreenCrewTests {
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(2.4f, 0f)]
    [InlineData(-2.4f, 4.4f)]
    public void A_pirate_near_another_player_stays(float dx, float dy) => Assert.True(OffscreenCrew.Near(dx, dy, 2f, 4f));

    [Theory]
    [InlineData(2.6f, 0f)]
    [InlineData(-2.6f, 0f)]
    [InlineData(0f, 4.6f)]
    [InlineData(0f, -4.6f)]
    public void One_far_from_that_player_too_goes_by_the_games_rule(float dx, float dy) =>
        Assert.False(OffscreenCrew.Near(dx, dy, 2f, 4f));
}
