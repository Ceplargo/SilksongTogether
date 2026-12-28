using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.3) The Huge Gull's glob lands once for each landing of the scene host's.</summary>
public class GlobLandingsTests {
    [Theory]
    [InlineData("Bay Gull Glob(Clone)", "Air", "Bounce Up", 0.02f, true)] // put back on the ground by the older word
    [InlineData("Bay Gull Glob(Clone)", "Air", "Bounce Horizontal", 0.02f, true)]
    [InlineData("Bay Gull Glob(Clone)", "Air", "Bounce Up", 0.6f, false)] // its second landing, which bursts it
    [InlineData("Bay Gull Glob(Clone)", "Air", "Init", 0.02f, false)] // just flung: a floor right below is a landing
    [InlineData("Bay Gull Glob(Clone)", "Air", "Air Wobble", 0.02f, false)]
    [InlineData("Bay Pirate Cannonball(Clone)", "Air", "Bounce Up", 0.02f, false)]
    public void A_glob_that_just_bounced_leaves_its_own_touch_out(string name, string state, string before, float since,
        bool skips) => Assert.Equal(skips, GlobLandings.SkipsTouch(name, "Control", state, before, since));

    [Theory]
    [InlineData("Bounce Up", "Ground Impact", 0.02f, true)] // the word of the landing it made itself
    [InlineData("Bounce Horizontal", "Wall Impact", 0.02f, true)]
    [InlineData("Bounce Up", "Wall Impact", 0.02f, false)] // the host's met a wall right after the ground
    [InlineData("Bounce Up", "Ground Impact", 0.6f, false)] // the host's second landing
    [InlineData("Bounce Up", "Burst", 0.02f, false)]
    [InlineData("Init", "Ground Impact", 0.02f, false)]
    public void The_hosts_word_of_that_landing_is_not_given_again(string before, string to, float since, bool skips) =>
        Assert.Equal(skips, GlobLandings.SkipsGiven("Bay Gull Glob(Clone)", "Control", "Air", before, since, to));
}
