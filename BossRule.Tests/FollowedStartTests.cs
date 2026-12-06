using Xunit;

namespace BossRule.Tests;

// (0.6 mini PC, opt-205's watch_leaves) A followed start counts the game that started the fight
public class FollowedStartTests {
    [Fact]
    public void The_server_names_the_sender_of_a_followed_start_and_leaves_other_states_alone() {
        Assert.Equal("Started in another game|10", FollowedStart.Stamp(FollowedStart.Prefix, 10));
        Assert.Equal("Arena Won: Wave 1", FollowedStart.Stamp("Arena Won: Wave 1", 10));
        Assert.Equal("Started in another game: x", FollowedStart.Stamp("Started in another game: x", 10));
    }

    [Fact]
    public void A_relayed_start_names_its_starter_and_a_bare_one_names_none() {
        Assert.True(FollowedStart.TryRead(FollowedStart.Stamp(FollowedStart.Prefix, 10), out var starter));
        Assert.Equal((ushort) 10, starter);
        Assert.True(FollowedStart.TryRead(FollowedStart.Prefix, out starter));
        Assert.Null(starter);
        Assert.True(FollowedStart.TryRead("Started in another game|x", out starter));
        Assert.Null(starter);
        Assert.False(FollowedStart.TryRead("Arena Won: Wave 1", out starter));
        Assert.False(FollowedStart.TryRead("Started in another game: x", out starter));
    }

    [Fact]
    public void The_starter_not_seen_in_the_arena_is_a_fighter_all_the_same() {
        // Ant_19's Beastfly: the scene host's view had the friend (10) out of the arena as its start ran
        Assert.Equal(new ushort[] { 10 }, FollowedStart.Others(new ushort[0], 10));
    }

    [Fact]
    public void The_starter_is_counted_once_and_no_starter_changes_nothing() {
        Assert.Equal(new ushort[] { 10 }, FollowedStart.Others(new ushort[] { 10 }, 10));
        Assert.Equal(new ushort[] { 5, 10 }, FollowedStart.Others(new ushort[] { 5 }, 10));
        Assert.Equal(new ushort[] { 5 }, FollowedStart.Others(new ushort[] { 5 }, null));
    }

    [Fact]
    public void A_followed_start_counts_its_starter() => Assert.True(FollowedStart.CountsStarter());
}
