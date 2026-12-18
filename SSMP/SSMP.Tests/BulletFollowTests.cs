using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class BulletFollowTests {
    [Fact]
    public void A_live_copy_bursts_once_the_hosts_bullet_has() {
        // the host's bullet burst on the host's hero as it spawned; the copy here, which no hero box touched, flew on
        // for 2.5 s (2026-12-08_131806-sweep-pair2)
        Assert.True(BulletFollow.BurstsNow(hostBurst: true, copyActive: true));
    }

    [Fact]
    public void A_copy_does_not_burst_before_the_host_or_twice() {
        Assert.False(BulletFollow.BurstsNow(hostBurst: false, copyActive: true));
        Assert.False(BulletFollow.BurstsNow(hostBurst: true, copyActive: false)); // it burst already, on its own
    }
}
