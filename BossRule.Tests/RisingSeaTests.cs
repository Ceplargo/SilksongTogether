using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.3) Bay_Treasure_Island's storm sea rose only in the game of the player who walked into its start area, on that
// game's own clock and by where its own hero stood (NOTES 3521)
public class RisingSeaTests {
    [Theory]
    [InlineData(300f, 28f, 1f)]   // the start ledge
    [InlineData(280f, 40f, 4.5f)] // well up the left side: the game's own fast rise
    [InlineData(300f, 40f, 1f)]   // as high, on the right side
    [InlineData(290f, 57f, 10f)]  // on the top
    public void One_player_sets_the_games_own_speed(float x, float y, float speed) =>
        Assert.Equal(speed, RisingSea.Speed(RisingSea.Storm, 25f, [(x, y)]));

    [Fact]
    public void The_sea_rises_for_the_player_furthest_behind() {
        Assert.Equal(1f, RisingSea.Speed(RisingSea.Storm, 25f, [(290f, 57f), (300f, 28f)]));
        Assert.Equal(4.5f, RisingSea.Speed(RisingSea.Storm, 25f, [(290f, 57f), (280f, 40f)]));
        Assert.Equal(1f, RisingSea.Speed(RisingSea.Storm, 25f, []));
    }

    // Bay_Ship_05: each game's water rose by its own player's height, up to 23 apart (NOTES 3863)
    [Theory]
    [InlineData(56f, 45f, 1f)]     // at the escape's door
    [InlineData(62f, 50f, 2.5f)]   // over the first climb
    [InlineData(78f, 50f, 5f)]     // far ahead of it
    public void The_galleons_water_has_the_games_own_speeds(float y, float sea, float speed) =>
        Assert.Equal(speed, RisingSea.Speed(RisingSea.Galleon, sea, [(325f, y)]));

    [Fact]
    public void The_galleons_water_never_hurries_for_the_one_ahead() =>
        Assert.Equal(1f, RisingSea.Speed(RisingSea.Galleon, 50f, [(325f, 93f), (320f, 56f)]));

    [Fact]
    public void It_rises_by_its_speed_and_stops_at_the_top() {
        Assert.Equal(20.5f, RisingSea.Step(RisingSea.Storm, 20f, 1f, 0.5f), 3);
        Assert.Equal(48.61f, RisingSea.Step(RisingSea.Storm, 48.5f, 10f, 1f), 3);
        Assert.Equal(47.5f, RisingSea.Step(RisingSea.Storm, 46f, 1f, 0.5f), 3);  // the last 3 units take the game's own second
        Assert.Equal(97.4f, RisingSea.Step(RisingSea.Galleon, 97f, 5f, 1f), 3);
    }

    [Theory]
    [InlineData("Rise", "Hazard Stop", "stop")]
    [InlineData("Check Respawn", "Hazard Stop", "stop")]
    [InlineData("Hazard Stop", "Reset Pos", "reset")]
    [InlineData("Restart Pause", "Rise", "rise")]
    [InlineData("Restart Pause", "Rise Slow", "rise")]  // the galleon's
    [InlineData("Idle", "Rise Slow", "")]
    [InlineData("Init", "Rise", "")]          // the start has its own word
    [InlineData("Rise", "Rise End", "")]
    [InlineData("Check Respawn", "Hazard Stop End", "")]  // caught at the top, back at the top: the others' sea goes on
    public void A_caught_players_game_tells_its_steps(string from, string to, string word) =>
        Assert.Equal(word, RisingSea.Told(from, to));

    [Fact]
    public void The_scene_hosts_word_carries_the_whole_sea() {
        Assert.True(RisingSea.TryParse(RisingSea.At(true, 21.25f, 4.5f), out var rising, out var y, out var speed));
        Assert.True(rising);
        Assert.Equal(21.25f, y);
        Assert.Equal(4.5f, speed);
        Assert.False(RisingSea.TryParse("stop", out _, out _, out _));
        Assert.False(RisingSea.TryParse("at|1|x|1", out _, out _, out _));
    }

    [Theory]
    [InlineData(9.6f, 40f, true)]    // came in by the submersible under a sea already up
    [InlineData(9.6f, 11.5f, false)] // in it as it starts: the game's own catch
    [InlineData(28f, 20f, false)]
    public void A_hero_under_the_sea_is_out_of_its_reach(float hero, float sea, bool under) =>
        Assert.Equal(under, RisingSea.Under(hero, sea));

    [Theory]
    [InlineData(10f, true)]   // the first shore's markers: under the sea where it starts again
    [InlineData(27.7f, false)]
    [InlineData(56.9f, false)]
    public void A_place_the_sea_covers_at_its_lowest_is_no_way_back(float markerY, bool drowned) =>
        Assert.Equal(drowned, RisingSea.Drowned(markerY));

    [Fact]
    public void A_sea_stopped_for_someone_who_never_came_back_goes_on() {
        Assert.False(RisingSea.GoesOn(6f));
        Assert.True(RisingSea.GoesOn(10.1f));
    }
}
