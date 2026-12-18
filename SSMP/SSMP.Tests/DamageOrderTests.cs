using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class DamageOrderTests {
    // (0.7 hits) the Phantom's Catch Hit Stab friend first under lag: a lost "on" snapshot resent after the newer "off"
    // turned the copy's box back on 270 ms late, on the side the Phantom then faced
    [Theory]
    [InlineData(3u, 7, 3u, 6, false)]  // the next one
    [InlineData(3u, 5, 3u, 6, true)]  // the lost "on", resent after the newer "off"
    [InlineData(3u, 6, 3u, 6, true)]  // the same one again
    [InlineData(3u, 2, 0u, -1, false)]  // none taken yet
    [InlineData(4u, 1, 3u, 500, false)]  // a new scene host counts from its own start
    [InlineData(2u, 900, 3u, 1, true)]  // the old scene host's, late
    [InlineData(3u, 0, 3u, 65535, false)]  // the count wraps
    public void Only_a_newer_snapshot_is_taken(uint epoch, int count, uint takenEpoch, int taken, bool old) {
        Assert.Equal(old, DamageOrder.IsOld(epoch, (ushort) count, takenEpoch, taken));
    }
}
