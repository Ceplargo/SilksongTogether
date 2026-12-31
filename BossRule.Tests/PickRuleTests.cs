using System;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.4, NOTES 4160) The same script, at its same pick, draws the same number in every game.</summary>
public class PickRuleTests {
    private static int Key(string room = "Belltown", string path = "NPCs/Greeter", string order = "/3/1", string fsm = "Dialogue",
        string state = "Idle", int action = 2) => PickRule.Key(room, path, order, fsm, state, action);

    // fixed values: string.GetHashCode differs from one run of a game to the next on some runtimes
    [Fact]
    public void The_same_pick_draws_the_same_in_every_game() => Assert.Equal((645871349, -946134344), (Key(), PickRule.Seed(7, 5, 3)));

    [Fact]
    public void Any_other_pick_draws_another() {
        var keys = new[] {
            Key(), Key(room: "Belltown_04"), Key(path: "NPCs/Greeter (1)"), Key(order: "/3/2"), Key(fsm: "Control"),
            Key(state: "Walk"), Key(action: 3), Key(path: "NPCs/Greeter/3", order: "/1"),  // the last: split elsewhere
        };
        Assert.Equal(keys.Length, keys.Distinct().Count());
        var seeds = new[] { PickRule.Seed(7, 5, 3), PickRule.Seed(8, 5, 3), PickRule.Seed(7, 6, 3), PickRule.Seed(7, 5, 4), PickRule.Seed(75, 3, 0) };
        Assert.Equal(seeds.Length, seeds.Distinct().Count());
    }

    // Unity's generator gives close seeds close first numbers, so a loop's picks must not be seeded 1, 2, 3
    [Fact]
    public void The_next_pick_is_not_seeded_next_door() => Assert.All(Enumerable.Range(0, 200), n =>
        Assert.True(Math.Abs((long)PickRule.Seed(7, 5, n + 1) - PickRule.Seed(7, 5, n)) > 1000));

    [Theory]
    [InlineData("Caravan_States/Flea Festival/Flea Game - Juggling/Bellfleas/Bellflea Juggler (3)", true)]
    [InlineData("NPC States/Normal/Tavern Dice Game/Play Point", true)]
    [InlineData("Black Thread States/Normal World/Dice Game Control/Dice Game/Dice/Die Diamond", true)]
    [InlineData("Catching Game Control", true)]
    [InlineData("Black Thread States/Normal World/Pin Gallery States/Here/Pin Challenge/Lady Bug Tiny", true)]
    [InlineData("GlobalPool/Caltrop(Clone)", true)]
    [InlineData("Caravan_States/Flea Festival/Fleas - Disabled During Games/Caravan Troupe Flea Festival Swimmer (1)", false)]
    [InlineData("Black Thread States/Normal World/Belltown Greeter NPC", false)]
    public void Minigames_and_clones_keep_their_own(string path, bool own) => Assert.Equal(own, PickRule.Own(path));

    [Fact]
    public void Each_pick_counts_by_itself_until_the_next_room() {
        var counts = new PickCounts();
        Assert.Equal([0, 1, 0, 2], new[] { counts.Next(5), counts.Next(5), counts.Next(-6), counts.Next(5) });
        counts.Clear();
        Assert.Equal(0, counts.Next(5));
    }

    [Fact]
    public void A_late_player_goes_on_from_the_counts_of_the_game_that_runs_the_room() {
        var (room, late) = (new PickCounts(), new PickCounts());
        for (var i = 0; i < 40; i++) room.Next(5);
        for (var key = -200; key < 0; key++) room.Next(key);
        late.Next(5);
        late.Next(9);  // which the room's game never picked
        var words = room.Write("Ann");
        Assert.InRange(words.Count, 2, 6);
        Assert.All(words, w => Assert.InRange(w.Length, 1, 720));
        Assert.All(words, w => Assert.True(late.Take(w, "Ann")));
        Assert.Equal((40, 1, 1, 1), (late.Next(5), late.Next(-200), late.Next(-1), late.Next(9)));
        Assert.Equal(40, room.Next(5));
    }

    [Theory]
    [InlineData("Picks: Bob\t5:40")]
    [InlineData("Picks? Ann")]
    [InlineData("Broken props: Ann")]
    public void Anothers_counts_and_other_words_change_nothing(string text) {
        var counts = new PickCounts();
        Assert.False(counts.Take(text, "Ann"));
        Assert.Equal(0, counts.Next(5));
    }
}
