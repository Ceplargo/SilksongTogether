using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class BenchRespawnsTests {
    [Theory]
    [InlineData(true, false, true, false)]   // a copy in a room another game runs
    [InlineData(true, false, false, false)]  // the runner's own copy, always off
    [InlineData(false, true, true, false)]   // an original held off for its copy
    [InlineData(false, true, false, true)]   // the runner's enemy, as in the game alone
    [InlineData(false, false, false, true)]  // nothing of SSMP's
    public void Only_the_runners_original_answers_a_bench_rest(bool copy, bool original, bool controlled, bool answers) =>
        Assert.Equal(answers, BenchRespawns.Answers(copy, original, controlled));

    [Theory]
    [InlineData(0f, 0f, true)]      // a player stands at its home
    [InlineData(-19f, 12f, true)]   // near the screen's edge, the camera shifted
    [InlineData(23.1f, 5f, false)]
    [InlineData(1.8f, 51f, false)]  // Bay_Fort_12's nearest, from its bench
    [InlineData(7.2f, 33.6f, false)]  // the nearest of all the bay's rooms, from the boat's bench in Bay_Island_Twins
    public void An_enemy_comes_back_only_where_no_player_sees_it(float x, float y, bool seen) =>
        Assert.Equal(seen, BenchRespawns.Seen([(100f + x, 50f + y), (900f, 900f)], 100f, 50f));
}
