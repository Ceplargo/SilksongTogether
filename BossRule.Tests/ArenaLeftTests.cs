using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

public class ArenaLeftTests {
    private static readonly string[][] Ant05b = [["Bone Hunter Child", "Bone Hunter Child (1)"], ["Tiny", "Tiny (1)"]];

    /// <summary>One player's game: what it noted as the room loaded, and what its arena still holds.</summary>
    private class Game(string[][] noted) {
        public readonly bool[][] InWave = noted.Select(w => w.Select(_ => true).ToArray()).ToArray();
        public readonly int?[][] Hp = noted.Select(w => w.Select(_ => (int?) 10).ToArray()).ToArray();
        private (string, List<ArenaLeft.Entry> Left)? _had;

        /// <summary>As this game runs the room: its list for its started waves, over the wire.</summary>
        public string Sends(int lastStarted) => ArenaLeft.Message("Battle Scene",
            from w in Enumerable.Range(0, lastStarted + 1)
            from i in Enumerable.Range(0, noted[w].Length)
            where ArenaLeft.Is(InWave[w][i], Hp[w][i])
            select new ArenaLeft.Entry(w, noted[w].Length, i, noted[w][i]));

        public void Hears(string text) => _had = ArenaLeft.Parse(text);

        /// <summary>The old runner quit: the listed originals leave their waves here too.</summary>
        public List<int> TakesOver() {
            var (take, differ) = ArenaLeft.Takes(noted, _had?.Left ?? []);
            foreach (var e in take) InWave[e.Wave][e.At] = false;
            return differ;
        }
    }

    // Ant_05b: the runner's second scout dug in and destroyed itself; the other game's original stayed in Wave 1
    [Fact]
    public void One_that_left_unfought_leaves_here_too() {
        Game runner = new(Ant05b), next = new(Ant05b);
        runner.InWave[0][1] = false;
        next.Hears(runner.Sends(0));
        Assert.Empty(next.TakesOver());
        Assert.Equal([true, false], next.InWave[0]);
        Assert.Equal([true, true], next.InWave[1]);
    }

    // a later wave is never on the list, whatever happened to its children
    [Fact]
    public void A_wave_not_started_is_left_whole() {
        Game runner = new(Ant05b), next = new(Ant05b);
        runner.InWave[0][1] = false;
        runner.InWave[1][0] = false;
        next.Hears(runner.Sends(0));
        next.TakesOver();
        Assert.Equal([true, true], next.InWave[1]);
        Assert.False(next.InWave[0][1]);
    }

    // a killed one goes by its health (ArenaWave.Gone), one without health (Dust_03's runners) by the list
    [Fact]
    public void A_killed_one_is_not_on_the_list_and_one_without_health_is() {
        Assert.False(ArenaLeft.Is(inWave: false, hp: 0));
        Assert.False(ArenaLeft.Is(inWave: false, hp: -3));
        Assert.False(ArenaLeft.Is(inWave: true, hp: 10));
        Assert.True(ArenaLeft.Is(inWave: false, hp: null));
        Assert.True(ArenaLeft.Is(inWave: false, hp: 10));
    }

    // the whole list goes each time: one back in its wave (a Song Handmaiden's Wake) is off it
    [Fact]
    public void One_back_in_its_wave_is_off_the_list() {
        Game runner = new(Ant05b), next = new(Ant05b);
        runner.InWave[0] = [false, false];
        next.Hears(runner.Sends(0));
        runner.InWave[0] = [true, false];
        next.Hears(runner.Sends(0));
        next.TakesOver();
        Assert.Equal([true, false], next.InWave[0]);
    }

    // the two games' notes differ: nothing of that wave, the other waves as listed
    [Fact]
    public void A_wave_noted_otherwise_is_left_whole() {
        Game runner = new(Ant05b), fewer = new([["Bone Hunter Child (1)"], Ant05b[1]]), named = new([["Bone Hunter Child", "Bone Hunter"], Ant05b[1]]);
        runner.InWave[0][1] = false;
        runner.InWave[1][0] = false;
        foreach (var next in new[] { fewer, named }) {
            next.Hears(runner.Sends(1));
            Assert.Equal([0], next.TakesOver());
            Assert.DoesNotContain(false, next.InWave[0]);
            Assert.Equal([false, true], next.InWave[1]);
        }
    }

    // the project's fourth condition: two takeovers in a row, a third player following all along
    [Fact]
    public void The_new_runners_list_keeps_the_old_ones() {
        Game first = new(Ant05b), second = new(Ant05b), third = new(Ant05b);
        first.InWave[0][1] = false;
        second.Hears(first.Sends(0));
        third.Hears(first.Sends(0));
        second.TakesOver();
        second.InWave[1][1] = false;
        third.Hears(second.Sends(1));
        third.TakesOver();
        Assert.Equal([true, false], third.InWave[0]);
        Assert.Equal([true, false], third.InWave[1]);
    }

    [Fact]
    public void Another_text_is_no_list() {
        Assert.Null(ArenaLeft.Parse(""));
        Assert.Null(ArenaLeft.Parse("Battle Scene|0|2|1"));
        Assert.Null(ArenaLeft.Parse("Battle Scene|x|2|1|Tiny"));
        Assert.Empty(ArenaLeft.Parse("Battle Scene")!.Value.Left);
    }
}
