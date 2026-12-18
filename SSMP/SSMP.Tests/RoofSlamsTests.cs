using SSMP.Game.Client.Entity.Action;
using Xunit;

public class RoofSlamsTests {
    // (0.7 looks, C9) the four events the Conchflies' Pt Slam FSMs listen for go to the other games
    [Theory]
    [InlineData("ROOF SLAM")]
    [InlineData("ROOF SLAM L")]
    [InlineData("ROOF SLAM R")]
    [InlineData("ROOF SLAM FLOOR")]
    public void The_roof_slams_go_to_every_game(string eventName) => Assert.True(RoofSlams.Sends(eventName));

    // and no other register event through this rule (SUMMON stays the scene host's)
    [Theory]
    [InlineData("SUMMON")]
    [InlineData("ROOF")]
    [InlineData("roof slam")]
    public void Other_events_do_not(string eventName) => Assert.False(RoofSlams.Sends(eventName));
}
