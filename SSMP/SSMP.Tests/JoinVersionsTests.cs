using System.Collections.Generic;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

public class JoinVersionsTests {
    private static (string ToFriend, string ToPlayers)? Join(
        (string? Coop, string? Game) host, (string? Coop, string? Game) friend
    ) => JoinVersions.Refusal(
        entry => entry == JoinVersions.Coop ? (host.Coop, friend.Coop) : (host.Game, friend.Game), "Bob");

    [Fact]
    public void The_same_versions_join() => Assert.Null(Join(("0.7.2", "1.1.33502"), ("0.7.2", "1.1.33502")));

    [Fact]
    public void An_older_co_op_is_told_to_update() {
        var refusal = Join(("0.7.10", "1.1.33502"), ("0.7.9", "1.1.33502"));
        Assert.Equal("you have co-op 0.7.9, the host has 0.7.10. You both need the same zip. Update yours.", refusal?.ToFriend);
        Assert.Equal("Bob can't join: they have co-op 0.7.9, you have 0.7.10. Bob has to update.", refusal?.ToPlayers);
    }

    [Fact]
    public void A_newer_game_waits_for_the_host() {
        var refusal = Join(("0.7.2", "1.1.33502"), ("0.7.2", "1.2.100"));
        Assert.Equal("you have game version 1.2.100, the host has 1.1.33502. Both games need the same version. " +
                     "The host has to update.", refusal?.ToFriend);
        Assert.Equal("Bob can't join: they have game version 1.2.100, you have 1.1.33502. Update yours.", refusal?.ToPlayers);
    }

    // a 0.7.1 friend names no game version: its co-op version refuses it, in words
    [Fact]
    public void A_friend_who_names_no_game_version_is_refused_by_its_co_op() =>
        Assert.StartsWith("you have co-op 0.7.1,", Join(("0.7.2", "1.1.33502"), ("0.7.1", null))?.ToFriend);

    // neither side's gap is a difference: a server without BossRule is left to the add-on check
    [Theory]
    [InlineData(null, "0.7.2")]
    [InlineData("0.7.2", null)]
    public void A_version_one_side_lacks_is_not_compared(string? host, string? friend) =>
        Assert.Null(Join((host, "1.1.33502"), (friend, "1.1.33502")));

    [Fact]
    public void Versions_that_are_no_numbers_name_nobody() =>
        Assert.Equal("Bob can't join: they have co-op test-b, you have test-a.",
            Join(("test-a", null), ("test-b", null))?.ToPlayers);
}
