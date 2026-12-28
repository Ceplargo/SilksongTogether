using System.Linq;
using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (0.7.1 looks, NOTES 2973) state and action names as Library_13's dump has them
public class StagePicksTests {
    [Theory]
    [InlineData("Pt1 Low 1", "ActivateGameObject")]
    [InlineData("High 4", "ActivateGameObject")]
    [InlineData("L Ptn 1", "ActivateGameObjectDelay")]
    [InlineData("Final Burst", "ActivateGameObject")]
    [InlineData("Final Burst", "ActivateGameObjectDelay")]
    public void A_pick_the_stage_sets_off_is_held(string state, string action) =>
        Assert.True(StagePicks.Holds(state, action));

    [Theory]
    [InlineData("Antic", "PlayParticleEmitter")] // the stage's glitter
    [InlineData("Intro Glitter", "PlayParticleEmitter")]
    [InlineData("Final Burst", "SendEventByName")] // FINAL BURST, to the boss
    [InlineData("Pt1 Low 1", "WaitRandom")] // its states run on, so a game taking the room over is mid-volley too
    [InlineData("Init", "ActivateAllChildren")] // switches the bursts off
    public void The_rest_of_the_stages_FSM_runs(string state, string action) =>
        Assert.False(StagePicks.Holds(state, action));

    [Fact]
    public void His_final_flares_are_left() => // the same five in every game, and harmless only by the state's own SetFsmBool
        Assert.False(StagePicks.Holds("Final Flare 1", "ActivateGameObject"));

    [Theory]
    [InlineData("Trobbio")]
    [InlineData("Tormented Trobbio")]
    public void Both_Trobbios_hold_both_pickers_picks_only(string enemy) =>
        Assert.Equal([("Flare Glitter", "Control", true), ("Trapdoor Bursts", "Control", true)], StagePicks.Senders[enemy]);

    [Fact]
    public void The_Skull_Kings_picker_is_held_whole_and_these_enemies_have_one() {
        Assert.Equal([("Boulders Battle", "Drop", false)], StagePicks.Senders["Skull King"]);
        Assert.Equal(["Blue Angel", "Blue Whale Boss", "Clover Dancer A", "Clover Dancer B", "Dancer A", "Skull King", "Tormented Trobbio", "Trobbio"],
            StagePicks.Senders.Keys.Order());
    }
}
