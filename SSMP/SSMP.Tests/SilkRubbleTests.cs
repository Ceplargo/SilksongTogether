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

    // a field with no scene host's seed draws as the game does
    [Fact]
    public void A_field_with_no_seed_draws_its_own() {
        SilkRubble.Clear();
        Assert.Null(SilkRubble.SpawnSeed(303, 0));
    }
}
