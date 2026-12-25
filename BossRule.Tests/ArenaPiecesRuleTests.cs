using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class ArenaPiecesRuleTests {
    [Theory]
    [InlineData("Under_10", "Break")] // past its 1.25 s of shaking, so it is gone before a late player reaches it
    [InlineData("Ant_08", "State 2,State 2")]
    [InlineData("Hang_04", "")] // its lamp drops in steps: a repeat would drop it again
    public void A_rooms_pieces_go_at_once_for_a_late_player(string room, string states) =>
        Assert.Equal(states, string.Join(",", ArenaPiecesRule.Of(room).Select(p => p.Gone)));

    [Theory]
    [InlineData("Ant_08", "Wall Chunk B,Wall Chunk C")] // its start script, run in the starter's game alone, breaks these two
    [InlineData("Under_10", "")] // its floor goes by an enemy, not by the start
    [InlineData("Bone_18", "")]
    public void The_pieces_an_arenas_start_breaks_go_in_each_game_as_its_arena_starts(string room, string paths) =>
        Assert.Equal(paths, string.Join(",", ArenaPiecesRule.AtStart(room).Select(p => p.Path)));

    [Fact]
    public void Only_the_cellars_start_script_runs_in_the_other_games_too() {
        Assert.Equal(new ArenaPiecesRule.Script("BattleStart Inspect Region", "Control", "Idle", "Wave 1 Start"),
            ArenaPiecesRule.StartScript("Ant_08"));
        Assert.Null(ArenaPiecesRule.StartScript("Under_10"));
    }

    [Theory]
    [InlineData(true, "State 1", false)]
    [InlineData(true, "", false)] // the room is still loading
    [InlineData(true, null, false)]
    [InlineData(true, "Antic", false)] // shaking: a player in the room has the event itself, and keeps the shake
    [InlineData(true, "Break", true)]
    [InlineData(false, "Deactivate", true)]
    [InlineData(false, "", true)] // the floor off
    public void A_piece_is_broken_once_it_gave_way_or_went_off(bool on, string? state, bool broken) =>
        Assert.Equal(broken, ArenaPiecesRule.Of("Under_10")[0].Broken(on, state));
}
