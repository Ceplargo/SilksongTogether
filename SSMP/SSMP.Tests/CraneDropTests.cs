using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class CraneDropTests {
    [Theory]
    [InlineData("DROP START", "Bay_Fort_06", true, 1f, true)]    // the other player's drop is saved here before this game's own
    [InlineData("DROP START", "Bay_Fort_06", true, 0f, false)]   // the doer's own drop, as in the game alone
    [InlineData("DROP START", "Bay_Fort_06", false, 1f, false)]  // already down: the game's own answer
    [InlineData("DROP START", "Bay_Fort_01", true, 1f, false)]
    [InlineData("STOP ROPE JITTER", "Bay_Fort_06", true, 1f, false)]
    public void A_waiting_crane_with_the_drop_saved_would_skip_it(string word, string room, bool platformOut, float progress, bool skips) =>
        Assert.Equal(skips, CraneDrop.Skips(word, room, platformOut, progress));
}
