using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// 0.7.3: 9 of 124 sparks on a pirate Cannon's flying ball in the scene host's game alone (2026-12-25's enemy rows)
public class StruckClangsTests {
    [Fact]
    public void The_hosts_clang_shows_on_a_copy_that_did_not_ring() {
        Assert.True(StruckClangs.Shows(float.PositiveInfinity));
        Assert.True(StruckClangs.Shows(0.5f)); // the strike before this one
        Assert.False(StruckClangs.Shows(0.05f)); // the friend's own needle rang it first
    }

    [Fact]
    public void A_copys_own_clang_after_the_word_is_the_same_strike() {
        Assert.True(StruckClangs.Mutes(0.05f));
        Assert.False(StruckClangs.Mutes(0.5f));
        Assert.False(StruckClangs.Mutes(float.PositiveInfinity));
    }
}
