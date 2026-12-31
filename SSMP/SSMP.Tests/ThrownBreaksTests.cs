using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// 0.6 enemies A, Task 4 (NOTES 951): the Lightbearer's globe broke on one game's own player and flew on in the other's
public class ThrownBreaksTests {
    [Fact]
    public void A_copy_that_broke_on_its_own_player_sends_it() {
        Assert.True(ThrownBreaks.Sends(true, true, true));
        Assert.False(ThrownBreaks.Sends(true, false, true)); // a wall, or another player's copy: the host's sees that too
        Assert.False(ThrownBreaks.Sends(false, true, true));
        Assert.False(ThrownBreaks.Sends(true, true, false));
    }

    [Fact]
    public void The_hosts_object_still_where_the_copy_was_goes_where_it_went() {
        Assert.True(ThrownBreaks.Applies(2, 2, 5, 8));
        Assert.False(ThrownBreaks.Applies(5, 2, 5, 8)); // it broke by itself already
        Assert.False(ThrownBreaks.Applies(3, 2, 5, 8)); // it moved on: no second break
        Assert.False(ThrownBreaks.Applies(2, 2, 9, 8));
        Assert.False(ThrownBreaks.Applies(2, 2, 2, 8));
    }

    // 0.7.4: what broke here hurts nobody here again, whatever word is still on its way
    [Theory]
    [InlineData(true, false, true, true, false)]   // its hurt box went off with the break: an older "on" leaves it off
    [InlineData(true, true, true, true, true)]     // still on by its own script: left on
    [InlineData(false, true, true, true, false)]   // the host's off is taken
    [InlineData(true, false, false, true, true)]   // a picture follows as ever
    [InlineData(true, false, true, false, true)]   // not broken here, or thrown again from the pool: a new copy
    public void A_copy_that_broke_here_is_not_made_to_hurt_again(bool hostOn, bool isOn, bool hurtBox, bool broke, bool on) =>
        Assert.Equal(on, ThrownBreaks.GivesOn(hostOn, isOn, hurtBox, broke));
}
