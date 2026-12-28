using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class ClamWindTests {
    // Bay_Island_Clam: from the state that starts its air to the one before it shuts
    [Theory]
    [InlineData("Start Updraft", true)]
    [InlineData("Opened", true)]
    [InlineData("Close Wait", true)]
    [InlineData("Sing", true)]
    [InlineData("Closed", false)]
    [InlineData("Closed Air", false)]
    [InlineData("Close", false)]
    [InlineData("Dead", false)]
    [InlineData("Open", null)] // from shut, or struck again while it blows: the air stays as it is
    [InlineData("Grab Bomb", null)]
    [InlineData("", null)]
    public void A_clams_state_says_whether_its_air_blows(string state, bool? blows) =>
        Assert.Equal(blows, ClamWind.Blows(state));

    // the air is told once, and one that never started yet (a friend who comes in late) is started
    [Theory]
    [InlineData("Close Wait", "Inactive", "ACTIVATE QUICK")]
    [InlineData("Close Wait", "Init", "ACTIVATE QUICK")]
    [InlineData("Close Wait", "", "ACTIVATE QUICK")]
    [InlineData("Close Wait", "Enter", null)]
    [InlineData("Close", "Enter", "DEACTIVATE")]
    [InlineData("Dead", "Active", "DEACTIVATE")]
    [InlineData("Closed", "Inactive", null)]
    [InlineData("Closed", "Init", null)]
    [InlineData("Closed", "Deactivate", null)]
    [InlineData("Open", "Enter", null)]
    public void The_air_is_told_only_what_it_does_not_do_yet(string clam, string air, string? told) =>
        Assert.Equal(told, ClamWind.Tell(clam, air));
}
