using System.Collections.Generic;
using BossRule;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.3) The mansion attendant's boards and catches, put up by one player, go up in the other games too.</summary>
public class MansionBoardRuleTests {
    [Theory]
    [InlineData(true, true, false, "Idle In Range", true)]
    [InlineData(true, true, false, "Rummage BG", true)]
    [InlineData(false, true, false, "Idle In Range", false)]  // the wish done, the boards not up there yet
    [InlineData(true, false, false, "Idle In Range", false)]  // told before the save came: waits for it
    [InlineData(true, true, true, "Idle In Range", false)]    // up here: never twice
    [InlineData(true, true, false, "Init", false)]            // the load puts them up by itself
    [InlineData(true, true, false, "Full Boards?", false)]
    [InlineData(true, true, false, "Put Boards Up", false)]   // this game's own player hands in too
    public void The_boards_go_up_once_told_and_saved(bool told, bool wishDone, bool up, string state, bool goes) =>
        Assert.Equal(goes, MansionBoardRule.GoUp(told, wishDone, up, state));

    [Theory]
    [InlineData("Bay Mansion Attendant", "Give Fish", 0, true)]
    [InlineData("Bay Mansion Attendant", "Give Fish", 80, false)]  // an ordinary hand-in waits for the counter
    [InlineData("Bay Mansion Attendant", "Quest Reward", 0, false)]
    [InlineData("Quest_Board", "Give Fish", 0, false)]
    public void A_hand_in_that_pays_nothing_goes_on(string character, string state, int pay, bool goesOn) =>
        Assert.Equal(goesOn, MansionBoardRule.NothingPaid(character, state, pay));

    [Fact]
    public void A_catch_another_player_handed_in_is_hung() {
        var tried = new HashSet<string>();
        Assert.Equal(["Blue"], MansionBoardRule.ToHang(["Angel", "Blue"], ["Angel"], tried));
    }

    [Fact]
    public void A_catch_with_no_board_to_hang_on_is_tried_once() {
        var tried = new HashSet<string>();
        Assert.Equal(["Blue"], MansionBoardRule.ToHang(["Blue"], [], tried));
        Assert.Empty(MansionBoardRule.ToHang(["Blue"], [], tried));
    }
}
