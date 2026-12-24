using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.7.1 looks: trobbios_projectile_bounce, up to 16 too many in one attack in the friend's game (2026-12-20_014735-sweep-pair2)
public class BombBouncesTests {
    [Theory]
    [InlineData("Floor", "Air", "Control", "Trobbio Bomb(Clone)", true)]
    [InlineData("Wall L", "Air", "Control", "Trobbio Cross Bomb(Clone)", true)]
    [InlineData("Wall R", "Air", "Control", "Trobbio Bomb(Clone)", true)]
    // its own guess that it stopped, which a copy placed on the host's path makes by itself (2026-12-20_034841)
    [InlineData("Hit R", "Stopped Fix", "Control", "Trobbio Cross Bomb(Clone)", true)]
    [InlineData("Hit L", "Stopped Fix", "Control", "Trobbio Bomb(Clone)", true)]
    [InlineData("Hit R", "Air", "Control", "Trobbio Bomb(Clone)", false)] // a nail's strike: the striking player's own
    [InlineData("Tink D", "Air", "Control", "Trobbio Bomb(Clone)", false)] // a nail's strike: the striking player's own
    [InlineData("Antic", "Air", "Control", "Trobbio Bomb(Clone)", false)] // its warning, which the host's state already brings
    [InlineData("Floor", "Air", "Other", "Trobbio Bomb(Clone)", false)]
    [InlineData("Floor", "Air", "Control", "Trobbio Tornado(Clone)", false)]
    public void Only_a_bombs_bounces_are_the_hosts(string state, string? before, string fsm, string name, bool listed) =>
        Assert.Equal(listed, BombBounces.Lists(state, before, fsm, name));

    [Theory]
    [InlineData(0, 0, 0)] // nothing new
    [InlineData(2, 3, 1)]
    [InlineData(1, 4, 3)] // two updates lost: the next one's count rings them all
    [InlineData(254, 1, 3)] // the byte wraps
    [InlineData(3, 0, 0)] // an older update, come late: none, not 253
    public void A_copy_rings_each_of_the_hosts_bounces_once(byte rung, byte host, int due) =>
        Assert.Equal(due, BombBounces.Due(rung, host));

    // three bombs whose throw's message was lost, silent as they left his hands (2026-12-20_103004-sweep-pair2, lag 50)
    [Theory]
    [InlineData(false, 1, 1)] // its throw missed here: the throw's ring is owed
    [InlineData(false, 3, 3)]
    [InlineData(true, 3, 0)] // out before this game came in: none
    [InlineData(false, 200, 0)] // too many to be one throw's: none now, and the next one still rings
    public void A_late_copy_owes_the_rings_of_a_missed_throw(bool cameIn, byte host, int due) {
        var rung = BombBounces.RungAtStart(cameIn, host);
        Assert.Equal(due, BombBounces.Due(rung, host));
        if (due == 0) Assert.Equal(1, BombBounces.Due(rung, (byte) (host + 1)));
    }
}
