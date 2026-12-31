using SSMP.Networking.Transport.SteamP2P;
using Xunit;

namespace SSMP.Tests;

public class LobbyAsksTests {
    private const ulong Friends = 11, Others = 22;

    private readonly LobbyAsks _asks = new();

    [Fact]
    public void The_answer_to_the_last_ask_counts_and_its_lobby_stays() {
        var ask = _asks.Ask(Friends);
        Assert.True(_asks.Wanted(ask));
        Assert.False(_asks.Leaves(ask, Friends, 0));
    }

    [Fact]
    public void An_answer_after_Back_does_not_count_and_its_lobby_is_left() {
        var enter = _asks.Ask(Friends);
        _asks.GiveUp();
        Assert.False(_asks.Wanted(enter));
        Assert.True(_asks.Leaves(enter, Friends, 0));

        var make = _asks.Ask();
        _asks.GiveUp();
        Assert.False(_asks.Wanted(make));
        Assert.True(_asks.Leaves(make, Others, 0)); // the made lobby's number comes with the answer
    }

    [Fact]
    public void Given_up_and_asked_again_for_the_same_lobby_only_the_second_answer_counts_and_nothing_is_left() {
        var first = _asks.Ask(Friends);
        _asks.GiveUp();
        var second = _asks.Ask(Friends);
        Assert.False(_asks.Wanted(first));
        Assert.False(_asks.Leaves(first, Friends, 0)); // the second is about to enter it
        Assert.True(_asks.Wanted(second));
        Assert.False(_asks.Leaves(first, Friends, Friends)); // the second's answer came first
    }

    [Fact]
    public void Given_up_and_asked_for_another_the_first_lobby_is_left_and_not_the_second() {
        var first = _asks.Ask(Friends);
        _asks.GiveUp();
        var second = _asks.Ask(Others);
        Assert.True(_asks.Leaves(first, Friends, 0));
        Assert.True(_asks.Leaves(first, Friends, Others));
        Assert.False(_asks.Leaves(second, Others, 0));
    }

    [Fact]
    public void The_lobby_the_player_is_in_is_never_left_by_a_late_answer() {
        var first = _asks.Ask(Friends);
        _asks.Ask(Friends);
        _asks.GiveUp();
        Assert.False(_asks.Leaves(first, Friends, Friends));
    }

    [Fact]
    public void An_ask_without_Back_that_a_later_one_replaced_does_not_count() {
        var code = _asks.Ask(Friends);
        var invite = _asks.Ask(Others);
        Assert.False(_asks.Wanted(code));
        Assert.True(_asks.Leaves(code, Friends, 0));
        Assert.True(_asks.Wanted(invite));
    }
}
