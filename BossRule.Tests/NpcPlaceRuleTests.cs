using BossRule;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.3) The bay's bartender walks, and the mansion's attendant comes and goes, as in the room's leading
/// game.</summary>
public class NpcPlaceRuleTests {
    [Theory]
    [InlineData("Idle", 0, 29.6f, 29.6f, null)]           // beside them there: stays
    [InlineData("Idle", 0, 29.6f, 29.8f, null)]           // near enough: no step
    [InlineData("Idle", 0, 28f, 30f, "Move R")]           // elsewhere: walks over
    [InlineData("Idle", 0, 30f, 28f, "Move L")]
    [InlineData("Idle", -1, 30f, 30f, "Move L")]          // walks there: walks here
    [InlineData("Idle", 1, 30f, 30f, "Move R")]
    [InlineData("Move L", -1, 28f, 29f, null)]            // walks on, past the place told as it began
    [InlineData("Move L", 0, 28.5f, 28f, null)]           // not there yet
    [InlineData("Move L", 0, 28f, 28f, "Move L End")]
    [InlineData("Move R", 0, 29f, 28f, "Move R End")]     // past it
    [InlineData("Move R", -1, 29f, 30f, "Move R End")]    // walks the other way there
    [InlineData("Convo Choice", 1, 29f, 31f, null)]       // in a talk here: stands
    [InlineData("Move L End", 1, 29f, 31f, null)]
    public void A_following_bartender_goes_where_the_leading_games_is(string state, int way, float x, float told, string? next) =>
        Assert.Equal(next, NpcPlaceRule.Step(state, way, x, told));

    [Theory]
    [InlineData("Move L", -1)]
    [InlineData("Move R", 1)]
    [InlineData("Idle", 0)]
    [InlineData("Move L End", 0)]
    [InlineData("Startle", 0)]
    public void A_walk_is_told_by_its_way(string state, int way) => Assert.Equal(way, NpcPlaceRule.Way(state));

    [Theory]
    [InlineData("Idle", false)]
    [InlineData("Move R", false)]
    [InlineData("Startle", false)]
    [InlineData("Sing", false)]
    [InlineData("State Check", true)]
    [InlineData("Talk 1", true)]
    [InlineData("Init", false)]
    public void A_talk_holds_the_walk(string state, bool talks) => Assert.Equal(talks, NpcPlaceRule.Talks(state));

    [Theory]
    [InlineData("Bay Mansion Attendant BG", 361.0781f)]
    [InlineData("front", 350.5f)]
    [InlineData("-1", 27.638f)]
    public void A_place_is_told_and_read_in_any_language(string where, float x) =>
        Assert.Equal((where, x), NpcPlaceRule.Read(NpcPlaceRule.Tell(where, x)));

    [Theory]
    [InlineData("")]
    [InlineData("front")]
    [InlineData("front|x")]
    public void A_word_that_is_no_place_is_none(string word) => Assert.Null(NpcPlaceRule.Read(word));
}
