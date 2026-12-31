using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.1 world) The number each game's flung pieces draw by: one for the room's players, new each visit.</summary>
public class DrawNumberTests {
    [Theory]
    [InlineData(30, 50, 20)]
    [InlineData(20, 50, 30)]
    [InlineData(50, 20, 30)]
    public void Players_who_come_in_one_by_one_agree(int first, int second, int third) {
        var numbers = new List<int>();
        foreach (var number in new[] { first, second, third }) {
            numbers.Add(number);
            Say(numbers, numbers.Count - 1, DrawNumber.Text(DrawNumber.Ask, number));
        }

        Assert.All(numbers, n => Assert.Equal(20, n));
    }

    [Fact]
    public void Two_who_come_in_together_agree_with_both_asks_on_the_way() {
        var (a, b) = (DrawNumber.Hear(7, "Break draws? 9")!.Value, DrawNumber.Hear(9, "Break draws? 7")!.Value);
        Assert.Equal((7, 7), (a.Number, b.Number));
        Assert.Equal((7, 7), (DrawNumber.Hear(a.Number, b.Reply!)!.Value.Number, DrawNumber.Hear(b.Number, a.Reply!)!.Value.Number));
    }

    [Fact]
    public void An_answer_is_not_answered() => Assert.Equal((3, null), DrawNumber.Hear(5, DrawNumber.Text(DrawNumber.Answer, 3)));

    [Theory]
    [InlineData("")]
    [InlineData("Break draws? x")]
    [InlineData("Broken props? Ann")]
    public void Anything_else_changes_nothing(string text) => Assert.Null(DrawNumber.Hear(5, text));

    [Fact]
    public void A_number_told_as_a_room_loads_goes_to_everyone_and_is_not_answered() {
        var word = DrawNumber.Text(DrawNumber.Told, 3);
        Assert.True(DrawNumber.ToEveryone(word));
        Assert.False(DrawNumber.ToEveryone(DrawNumber.Text(DrawNumber.Ask, 3)));
        Assert.Equal((3, null), DrawNumber.Hear(5, word));
        Assert.Equal((3, null), (DrawNumber.ReadTold(word), DrawNumber.ReadTold(DrawNumber.Text(DrawNumber.Answer, 3))));
        Assert.Equal((5, null), DrawNumber.Hear(5, DrawNumber.Text(DrawNumber.Told, DrawNumber.Empty)));  // no number
    }

    [Fact]
    public void A_later_player_begins_with_the_number_told_for_that_room() {
        var visits = new VisitNumbers();
        Assert.Equal(9, visits.Enter("Belltown", 9));
        visits.Told("Belltown", 5);
        visits.Told("Belltown", 7);  // loaded again: the last one
        Assert.Equal((7, 9), (visits.Enter("Belltown", 9), visits.Enter("Bonetown", 9)));
    }

    [Fact]
    public void A_room_left_empty_draws_anew_and_one_with_company_goes_on() {
        var visits = new VisitNumbers();
        visits.Told("Belltown", 5);
        visits.Leave("Belltown", 5, company: true);
        Assert.Equal(5, visits.Enter("Belltown", 9));
        visits.Leave("Belltown", 5, company: false);
        Assert.Equal(9, visits.Enter("Belltown", 9));
        visits.Told("Belltown", 5);
        visits.Told("Belltown", DrawNumber.Empty);  // the last player there left
        Assert.Equal(9, visits.Enter("Belltown", 9));
    }

    // everyone else in the room hears it; whoever answers is heard by everyone but itself
    private static void Say(List<int> numbers, int from, string text) {
        foreach (var i in Enumerable.Range(0, numbers.Count).Where(i => i != from)) {
            var heard = DrawNumber.Hear(numbers[i], text)!.Value;
            numbers[i] = heard.Number;
            if (heard.Reply is { } reply) Say(numbers, i, reply);
        }
    }
}
