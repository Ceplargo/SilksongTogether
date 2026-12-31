using System.Linq;
using SSMP.Game.Client;
using UnityEngine;
using Xunit;

namespace SSMP.Tests;

public class ClientPlayerDataTests {
    // (0.7.4) with 8 copies instead of 64 one that a player had is another player's a few room entries later: whose copy it
    // is (PlayerManager's CrestOf) and which copy a player gives back must follow who has it now
    [Fact]
    public void A_copy_that_went_back_is_only_its_next_players() {
        var copy = new GameObject();
        var first = new ClientPlayerData { Id = 1, Username = "first", PlayerObject = copy };
        var second = new ClientPlayerData { Id = 2, Username = "second" };

        first.ForgetCopy();
        second.PlayerObject = copy;

        Assert.Null(first.PlayerObject);
        Assert.Same(second, new[] { first, second }.First(p => p.PlayerObject == copy));
    }
}
