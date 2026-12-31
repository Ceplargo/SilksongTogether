using System.IO;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

// (0.7.4, NOTES 4250) a fight's start made by the player whose game does not run the room, where the boss is off
public class OffStartTests {
    private static readonly BossStart Queen = new("fsm", "Hunter Queen Boss", "Control", "BG Dance", "CHALLENGE", From: "Challenge Region");

    [Theory]
    [InlineData("CHALLENGE", false, true)]
    [InlineData("CHALLENGE", true, false)] // the boss is on here: her own FSM hears it
    [InlineData("CHALLENGE START", false, false)] // the taunt's first word, not her start
    public void The_start_of_a_boss_that_is_off_here_is_kept(string sent, bool bodyOn, bool kept) =>
        Assert.Equal(kept, OffStart.Takes(Queen, sent, bodyOn));

    [Fact]
    public void A_start_no_player_makes_is_left_alone() =>
        Assert.False(OffStart.Takes(Queen with { From = null }, "CHALLENGE", false));

    [Theory]
    [InlineData(10f, null, true)]
    [InlineData(11.9f, 10f, false)]
    [InlineData(12f, 10f, true)]
    public void The_running_game_is_told_again_until_the_fight_is_on(float now, float? told, bool tells) =>
        Assert.Equal(tells, OffStart.TellsNow(now, told));

    [Fact]
    public void The_catalog_marks_karmelitas_challenge_and_bonetowns_rest() {
        var shipped = BossCatalog.Load(File.ReadAllText(Path.Combine("..", "..", "..", "..", "BossRule", "bosses.json")));
        Assert.Equal([("defeatedAntQueen", "Challenge Region"), ("skullKingKilled", "RestBench")],
            shipped.Where(b => b.Start.From != null).Select(b => (b.Flag, b.Start.From!)));
    }
}
