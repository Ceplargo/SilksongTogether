using Xunit;

namespace BossRule.Tests;

// (0.7 sounds B, NOTES 2152/2154) the game alone sets a heart's win flag only at its return from the memory; in coop the
// first game back set it while its own +1 was skipped as the leader's, and a leader that never came back (the host's
// game quit inside the memory, its save taken on the way out) left the flag on disk without the heart. Now each game in
// the run asks at its own add, and the server grants the run's first ask: the heart comes with the flag, in one game
public class HeartGrantsTests {
    private const ushort Host = 0, Friend = 1, Third = 2;

    [Theory]  // the three one_reward hearts (cutscenes.json)
    [InlineData("silk_heart_bellbeast")]
    [InlineData("silk_heart_lacetower")]
    [InlineData("silk_heart_wardboss")]
    public void The_runs_first_ask_is_granted_and_the_rest_refused(string name) {
        var grants = new HeartGrants();
        grants.Opened(name, Host);
        Assert.True(grants.Ask(Friend, name, Host));  // the friend back first gives, with its flag
        Assert.False(grants.Ask(Host, name, HeartGrants.Me));  // the leader, later
        Assert.False(grants.Ask(Third, name, Host));
    }

    [Fact]
    public void A_leaders_own_ask_names_its_run_by_the_asker() {
        var grants = new HeartGrants();
        grants.Opened("silk_heart_bellbeast", Friend);
        Assert.True(grants.Ask(Friend, "silk_heart_bellbeast", HeartGrants.Me));
        Assert.False(grants.Ask(Host, "silk_heart_bellbeast", Friend));
    }

    [Fact]
    public void A_new_run_of_the_same_heart_by_its_leader_grants_again() {
        var grants = new HeartGrants();
        grants.Opened("silk_heart_bellbeast", Host);
        Assert.True(grants.Ask(Friend, "silk_heart_bellbeast", Host));
        grants.Given(Friend, "silk_heart_bellbeast", Host);
        grants.Opened("silk_heart_bellbeast", Host);
        Assert.True(grants.Ask(Host, "silk_heart_bellbeast", Host));
    }

    [Fact]
    public void A_grantee_gone_before_its_add_passes_the_grant_to_the_next_that_asked() {
        var grants = new HeartGrants();
        grants.Opened("silk_heart_bellbeast", Host);
        Assert.True(grants.Ask(Friend, "silk_heart_bellbeast", Host));
        Assert.False(grants.Ask(Third, "silk_heart_bellbeast", Host));
        Assert.False(grants.Ask(Host, "silk_heart_bellbeast", Host));
        Assert.Equal(new[] { (Third, "silk_heart_bellbeast") }, grants.Gone(Friend));
        Assert.Empty(grants.Gone(Friend));
    }

    [Fact]
    public void A_grantee_gone_with_no_one_waiting_leaves_the_grant_to_the_next_that_asks() {
        var grants = new HeartGrants();
        grants.Opened("silk_heart_bellbeast", Host);
        Assert.True(grants.Ask(Friend, "silk_heart_bellbeast", Host));
        Assert.Empty(grants.Gone(Friend));
        Assert.True(grants.Ask(Host, "silk_heart_bellbeast", Host));
    }

    [Fact]
    public void A_given_grant_is_not_passed_and_a_gone_waiter_is_not_granted() {
        var grants = new HeartGrants();
        grants.Opened("silk_heart_bellbeast", Host);
        Assert.True(grants.Ask(Friend, "silk_heart_bellbeast", Host));
        Assert.False(grants.Ask(Third, "silk_heart_bellbeast", Host));
        Assert.False(grants.Ask(Host, "silk_heart_bellbeast", Host));
        Assert.Empty(grants.Gone(Third));  // a waiter gone: off the list
        grants.Given(Friend, "silk_heart_bellbeast", Host);
        Assert.Empty(grants.Gone(Friend));
        Assert.False(grants.Ask(Host, "silk_heart_bellbeast", Host));
    }

    [Fact]
    public void An_ask_before_the_runs_start_reached_the_server_is_still_one_grant() {
        var grants = new HeartGrants();
        Assert.True(grants.Ask(Friend, "silk_heart_bellbeast", Host));
        Assert.False(grants.Ask(Host, "silk_heart_bellbeast", Host));
    }

    [Fact]
    public void With_one_grant_off_every_ask_is_granted() {  // the twin's fault: two adds at once
        var grants = new HeartGrants();
        grants.Opened("silk_heart_bellbeast", Host);
        Assert.True(grants.Ask(Friend, "silk_heart_bellbeast", Host, oneGrant: false));
        Assert.True(grants.Ask(Host, "silk_heart_bellbeast", Host, oneGrant: false));
    }
}
