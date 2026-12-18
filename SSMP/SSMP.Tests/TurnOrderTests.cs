using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class TurnOrderTests {
    [Fact]
    public void A_newer_turn_is_applied() {
        Assert.True(TurnOrder.Applies(3, 101, 3, 100));
        Assert.True(TurnOrder.Applies(0, 7, 0, -1)); // none applied yet
    }

    [Fact]
    public void A_resent_older_turn_is_dropped() {
        // the Driller's 105 degrees, resent after 180 had come
        Assert.False(TurnOrder.Applies(3, 40, 3, 44));
        Assert.False(TurnOrder.Applies(3, 44, 3, 44));
    }

    [Fact]
    public void Numbers_wrap() {
        Assert.False(TurnOrder.Applies(3, 65535, 3, 2));
        Assert.True(TurnOrder.Applies(3, 1, 3, 65535));
    }

    [Fact]
    public void A_new_hosts_first_change_is_taken_in_a_third_players_game() {
        // that game is told of no host change: the old host (epoch 4) sent 10, the new one (epoch 5) counts from 1
        Assert.True(TurnOrder.Applies(5, 1, 4, 10));
    }

    [Fact]
    public void An_old_hosts_resend_after_the_new_hosts_change_is_dropped() {
        Assert.False(TurnOrder.Applies(4, 11, 5, 1));
    }
}
