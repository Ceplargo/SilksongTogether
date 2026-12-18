using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds A: the Bell Beast's AtkBell copy, stalled at its peak through the host's landing and placed at the host's
// rising place, never rang its Bounce (the mini PC's SBE1 and SBE2, no lag)
public class PlacedLandingsTests {
    private const string Bell = "BoneBeast AtkBell L";

    [Fact]
    public void A_copy_placed_rising_past_the_hosts_landing_enters_the_bounce() {
        // SBE1: the copy at its peak (about 0, or falling after the stall's physics steps); the host's bell 43 ms after
        // its bounce
        Assert.Equal("Bounce", PlacedLandings.Lands(Bell, "Control", "In Air", "In Air", 0f, 11.5f, 1f, true));
        Assert.Equal("Bounce", PlacedLandings.Lands(Bell, "Control", "In Air", "In Air", -9f, 6f, 1f, true));
    }

    [Fact]
    public void Twin_a_late_update_of_the_rise_it_bounced_itself_enters_nothing() {
        // 2026-12-12_135629, lag 50 and the friend's updates 0.2 s late: the copy rang its own landing, then 0.25 s on
        // the late update of the host's rise from that same landing came, with no fall of the host's after the copy's
        // bounce; entered, it rang a second time
        Assert.Null(PlacedLandings.Lands(Bell, "Control", "In Air", "In Air", -1f, 11.5f, 0.26f, false));
    }

    [Fact]
    public void Twin_one_that_follows_a_rise_it_shares_or_bounced_itself_enters_nothing() {
        Assert.Null(PlacedLandings.Lands(Bell, "Control", "In Air", "In Air", 8f, 7.2f, 1f, true)); // the same rise
        Assert.Null(PlacedLandings.Lands(Bell, "Control", "In Air", "In Air", -3f, -4f, 1f, true)); // both falling
        Assert.Null(PlacedLandings.Lands(Bell, "Control", "In Air", "In Air", 0f, 11.5f, 0.05f, true)); // its own rang
        Assert.Null(PlacedLandings.Lands(Bell, "Control", "Launched Up", "In Air", 0f, 11.5f, 1f, true)); // ThroughStates
        Assert.Null(PlacedLandings.Lands(Bell, "Control", "In Air", "Bounce", 0f, 11.5f, 1f, true)); // Give enters it
        Assert.Null(PlacedLandings.Lands("BoneBeast DropBell L", "Control", "In Air", "In Air", 0f, 11.5f, 1f, true));
    }
}
