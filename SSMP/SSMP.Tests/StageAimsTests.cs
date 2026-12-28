using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (0.7.3) state names as Bay_Cave_10's dump has them
public class StageAimsTests {
    [Theory]
    [InlineData("Angel_Lense_Grab C", true)]
    [InlineData("RapidShot B", true)]
    [InlineData("Drop Plat 1", false)]
    [InlineData("RapidShot", false)]
    public void Her_lenses_and_beams_aim(string name, bool aims) => Assert.Equal(aims, StageAims.Has(name));

    [Theory]
    [InlineData("Init Aim")]
    [InlineData("Firing")]
    [InlineData("Grabber")]
    [InlineData("Grabber Pos")]
    [InlineData("Grabber Pos 2")]
    [InlineData("Grabber Pos 3")]
    public void An_aiming_state_keeps_the_player_picked_before_it(string state) {
        Assert.True(StageAims.Aims(state));
        Assert.False(StageAims.Picks(state));
    }

    [Theory]
    [InlineData("Dormant")]
    [InlineData("Idle")]
    [InlineData("Pause")]
    public void The_player_is_picked_at_rest(string state) => Assert.True(StageAims.Picks(state));

    [Theory]
    [InlineData("Multihit Effects")] // on the hero it hit
    [InlineData("Grabber Stop")]
    [InlineData("Antic")] // between a beam's place and its fire: neither, so the player stays
    public void The_rest_is_left(string state) {
        Assert.False(StageAims.Aims(state));
        Assert.False(StageAims.Picks(state));
    }
}
