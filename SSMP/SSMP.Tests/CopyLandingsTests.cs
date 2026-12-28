using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class CopyLandingsTests {
    [Fact]
    public void The_dropping_blade_spiders_landing_is_placed_at_once() =>
        Assert.True(CopyLandings.PlacesAt(EntityType.PharlidDiver, "Attack End", "Library_09"));

    [Theory]
    [InlineData("Attack")] // its fall keeps the smoothing
    [InlineData("Jump")]
    [InlineData("Retract Idle")]
    public void Its_other_clips_keep_the_smoothing(string clip) =>
        Assert.False(CopyLandings.PlacesAt(EntityType.PharlidDiver, clip, "Library_09"));

    [Theory]
    [InlineData("Downslash Swipe", true)]
    [InlineData("Downslash", false)] // its dive keeps the smoothing
    [InlineData("Downslash Antic", false)]
    public void The_hookshot_pirates_dive_lands_at_once(string clip, bool placed) =>
        Assert.Equal(placed, CopyLandings.PlacesAt(EntityType.BayPirateHookshot, clip, "Bay_Ship_03"));

    [Fact]
    public void Another_enemys_clip_of_that_name_keeps_the_smoothing() =>
        Assert.False(CopyLandings.PlacesAt(EntityType.SkullBrute, "Attack End", "Library_09"));

    [Theory]
    [InlineData("Drop Slash", "Cog_Dancers", true)]
    [InlineData("Catch Spin", "Cog_Dancers", true)]
    [InlineData("Catch Alone", "Cog_Dancers", true)]
    [InlineData("Jump", "Cog_Dancers", false)] // her fall keeps the smoothing
    [InlineData("Drop Slash", "Clover_10", false)] // the Clover Dancers are of the same type
    public void The_cogwork_dancers_landings_and_catches_are_placed_at_once(string clip, string room, bool placed) =>
        Assert.Equal(placed, CopyLandings.PlacesAt(EntityType.CogworkDancers, clip, room));

    [Fact]
    public void Only_a_cogwork_dancers_place_and_turn_go_with_her_clip() {
        Assert.True(CopyLandings.SendsWithClip(EntityType.CogworkDancers, "Cog_Dancers"));
        Assert.False(CopyLandings.SendsWithClip(EntityType.CogworkDancers, "Clover_10"));
        Assert.False(CopyLandings.SendsWithClip(EntityType.PharlidDiver, "Library_09"));
    }

    [Theory]
    [InlineData("Cog_Dancers", true, true)]
    [InlineData("Cog_Dancers", false, false)] // her beam has no smoothing: the action places it
    [InlineData("Clover_10", true, false)]
    public void Only_a_cogwork_dancers_body_waits_for_its_sent_place(string room, bool eases, bool waits) =>
        Assert.Equal(waits, CopyLandings.LeavesPlace(room, eases));
}
