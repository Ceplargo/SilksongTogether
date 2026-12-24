using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B: the Dock Foremen's rocks, small_fireball_projectile_bounce missing in the friend's game in every order
// (106 host bounces, 75 in the friend's game; 2026-12-09_125134-sweep-pair2)
public class RockBouncesTests {
    [Fact]
    public void A_copys_own_bounce_plays_no_sound() {
        Assert.True(RockBounces.CopyMutes(true));
        Assert.False(RockBounces.CopyMutes(false)); // the scene host's rock, an unfollowed fireball: as before
    }

    [Fact]
    public void A_bounce_is_one_counted_down() {
        Assert.True(RockBounces.Bounced(3, 2));
        Assert.True(RockBounces.Bounced(0, -1)); // its last bounce: the game counts on below zero
        Assert.False(RockBounces.Bounced(2, 2)); // not terrain, or in its explode warning: no bounce, nothing sent
    }

    // 0.7.1 world: the Dock Foremen's rock copy blew up in the lava 0.12 s before the host's (2026-12-20_232123-sweep)
    [Fact]
    public void A_waiting_copy_holds_until_the_next_update() {
        Assert.True(RockBounces.CopyHoldsInLava(3.5f, 3.5f));
        Assert.False(RockBounces.CopyHoldsInLava(3.5f, 3.6f));
        Assert.False(RockBounces.CopyHoldsInLava(-1f, 3.6f));
    }

    [Fact]
    public void A_followed_copy_in_lava_waits_for_the_host() {
        Assert.True(RockBounces.CopyWaitsInLava(true, true));
        Assert.False(RockBounces.CopyWaitsInLava(false, true)); // the scene host's rock, or a copy let go: the game's own
        Assert.False(RockBounces.CopyWaitsInLava(true, false)); // a player's box or anything else: as before
    }
}
