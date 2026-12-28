using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class SilkRubbleTests {
    // (0.7 looks) the Cradle_03 dump: Boss Scene/Rubble Fields/Rubble Field L, M and R, each a Rock Spawn of two actions
    [Theory]
    [InlineData("Rubble Field L")]
    [InlineData("Rubble Field M")]
    [InlineData("Rubble Field R")]
    public void Her_three_fields_are_fields(string name) => Assert.True(SilkRubble.IsField(SilkRubble.FieldsParent, name));

    [Theory]
    [InlineData("Boss Scene", "Rubble Fields")]
    [InlineData("Boss Scene", "Rubble Field M")]
    [InlineData("Rubble Field M", "Field Damager")]
    public void Nothing_else_is(string parent, string name) => Assert.False(SilkRubble.IsField(parent, name));

    // the host's game and the friend's take the same seed for an attack (fields 101 and 202: each game's own object)
    // and their boulders draw alike, spawn by spawn and action by action
    [Fact]
    public void Both_games_draw_each_boulder_alike() {
        SilkRubble.Clear();
        SilkRubble.Take(101, 12345);
        SilkRubble.Take(202, 12345);
        var host = new System.Collections.Generic.List<int?>();
        var friend = new System.Collections.Generic.List<int?>();
        for (var spawn = 0; spawn < 5; spawn++) {
            foreach (var action in new[] { 0, 1 }) {
                host.Add(SilkRubble.SpawnSeed(101, action));
                SilkRubble.Spawned(101, action);
                friend.Add(SilkRubble.SpawnSeed(202, action));
                SilkRubble.Spawned(202, action);
            }
        }

        Assert.Equal(host, friend);
        Assert.Equal(10, new System.Collections.Generic.HashSet<int?>(host).Count);
        Assert.DoesNotContain(null, host);
    }

    // a new attack starts on its own seed, from its first boulder
    [Fact]
    public void A_new_attack_starts_again() {
        SilkRubble.Clear();
        SilkRubble.Take(101, 7);
        var first = SilkRubble.SpawnSeed(101, 0);
        SilkRubble.Spawned(101, 0);
        SilkRubble.Take(101, 8);
        Assert.NotEqual(first, SilkRubble.SpawnSeed(101, 0));
        SilkRubble.Take(101, 7);
        Assert.Equal(first, SilkRubble.SpawnSeed(101, 0));
    }

    // her ATTACK CLEAR reaches the other games' fields and spike floors; other register events keep their rules
    [Fact]
    public void Her_attack_clear_goes_to_the_other_games() {
        Assert.True(SilkRubble.PassesClear("ATTACK CLEAR"));
        Assert.False(SilkRubble.PassesClear("ATTACK"));
        Assert.False(SilkRubble.PassesClear(null));
    }

    // a wave's boulders by the frames a game draws: its times from the wave's start (Rock Spawn, 0.25 s apart)
    private static System.Collections.Generic.List<float> Wave(int field, float length, params (float At, float Stop)[] stops) {
        var times = new System.Collections.Generic.List<float>();
        for (var t = 0f; t < length;) {
            var step = 0.008f;
            foreach (var (at, stop) in stops) {
                if (t <= at && t + step > at) {
                    step = stop;
                }
            }

            t += step;
            if (SilkRubble.Due(field, 1, t, 0.25f, length)) {
                times.Add(t);
            }
        }

        return times;
    }

    private static void Even(System.Collections.Generic.List<float> times, int count, params int[] late) {
        Assert.Equal(count, times.Count);
        for (var i = 0; i < count; i++) {
            if (System.Array.IndexOf(late, i + 1) < 0) {
                Assert.InRange(times[i], (i + 1) * 0.25f - 0.001f, (i + 1) * 0.25f + 0.009f);
            }
        }
    }

    // (0.7.3) the friend's game stopped for 0.13 s as the 4th was due: the rest of the wave fell 0.11 s late and one
    // never came, and the field's next wave ran 0.14 s early (2026-12-27_061845-sweep-pair3)
    [Fact]
    public void A_long_frame_makes_one_boulder_late_and_no_other() {
        SilkRubble.Clear();
        Even(Wave(101, 2.5f, (0.98f, 0.13f)), 9, 4);
        Even(Wave(101, 2.5f), 9);
    }

    // longer than two boulders' wait: those due in it fall one a frame, and no more than the wave's own count
    [Fact]
    public void A_stop_longer_than_two_boulders_wait_drops_no_burst() {
        SilkRubble.Clear();
        var times = Wave(101, 2.5f, (0.98f, 0.6f));
        Assert.Equal(times.Count, new System.Collections.Generic.HashSet<float>(times).Count);
        Even(times, 9, 4, 5, 6);
        Even(Wave(101, 2.5f), 9);
    }

    // each wave starts at 0, as a fresh fight's first does, and has that wave's count: 9, or 19 of the long attack
    [Fact]
    public void Every_wave_is_as_the_first() {
        SilkRubble.Clear();
        Even(Wave(101, 2.5f), 9);
        Even(Wave(101, 5f), 19);
        Even(Wave(101, 1.1f), 4); // cut short by her ATTACK CLEAR
        Even(Wave(101, 2.5f), 9);
    }

    // a field with no scene host's seed draws as the game does
    [Fact]
    public void A_field_with_no_seed_draws_its_own() {
        SilkRubble.Clear();
        Assert.Null(SilkRubble.SpawnSeed(303, 0));
    }
}
