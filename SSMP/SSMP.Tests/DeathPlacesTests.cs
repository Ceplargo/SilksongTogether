using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class DeathPlacesTests {
    // the crawler's Crush Death: the scene host's place came with the action
    [Fact]
    public void A_copys_effects_come_from_the_sent_place() => Assert.True(DeathPlaces.FromHostPlace(true));

    // an older sender, or no target: the copy's own place, as before
    [Fact]
    public void With_no_place_sent_the_copy_uses_its_own() => Assert.False(DeathPlaces.FromHostPlace(false));
}
