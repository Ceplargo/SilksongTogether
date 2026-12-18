using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B (the project's ruling, 2026-12-09): Moorwing's copy rang Greymoor_08's rags in the friend's game
// only, its Enemy Physics Pusher touching links her original never touched (2026-12-09_005511-sweep-pair2)
public class ChainTouchesTests {
    [Fact]
    public void A_copys_touch_on_a_chain_link_is_passed_by() {
        Assert.True(ChainTouches.CopyPasses(true));
        Assert.False(ChainTouches.CopyPasses(false)); // the scene host's original, a hero, a falling prop: as before
    }

    [Fact]
    public void A_links_touches_are_sent_at_most_one_per_gap() {
        Assert.True(ChainTouches.Due(1.0, double.NegativeInfinity)); // its first
        Assert.False(ChainTouches.Due(1.02, 1.0)); // a second contact of the link in the same physics step
        Assert.True(ChainTouches.Due(1.05, 1.0)); // the link touched again after leaving the body: the host rang it
    }

    // the friend-first page (2026-12-09): Moorwing's Double Flap 4, environment_chain_move missing 3 of 13 in the
    // friend's game; a body swinging through a chain touches its links within 0.1 s of each other
    [Fact]
    public void Each_link_is_its_own_key() {
        Assert.Equal(11, ChainTouches.Key(11, 7));
        Assert.Equal(12, ChainTouches.Key(12, 7));
    }
}
