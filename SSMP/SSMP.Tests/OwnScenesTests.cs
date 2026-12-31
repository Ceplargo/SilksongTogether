using System.Collections.Generic;
using SSMP.Game;
using Xunit;

namespace SSMP.Tests;

public class OwnScenesTests {
    private const string Gate = "SeenLastJudgeGateOpen";
    private const string Citadel = "visitedCitadel";

    /// <summary>A host start with these shared values set; returns the host's list, the friends' lists changed in place.</summary>
    private static List<string> Host(List<string>? host, List<List<string>> friends, params string[] set) {
        host ??= [];
        OwnScenes.AtHostStart(host, friends, name => System.Array.IndexOf(set, name) >= 0);
        return host;
    }

    [Fact]
    public void A_scene_nobody_saw_yet_is_unseen_for_the_host_and_each_stored_friend() {
        var friend = new List<string>();
        var host = Host(null, [friend]);

        Assert.True(OwnScenes.Unseen(host, Gate));
        Assert.True(OwnScenes.Unseen(friend, Gate));
    }

    [Fact]
    public void Seeing_a_scene_counts_for_that_player_only() {
        var friend = new List<string>();
        var host = Host(null, [friend]);

        OwnScenes.MarkSeen(host, Citadel);

        Assert.False(OwnScenes.Unseen(host, Citadel));
        Assert.True(OwnScenes.Unseen(friend, Citadel));
        Assert.True(OwnScenes.Unseen(host, Gate));
    }

    [Fact]
    public void The_gate_seen_counts_as_the_arrival_seen_but_not_the_other_way() {
        // Coral_10 begins the quest only once, so a player who comes later never sets the arrival's value there
        var gate = Host(null, []);
        OwnScenes.MarkSeen(gate, Gate);
        Assert.False(OwnScenes.Unseen(gate, Citadel));

        var arrival = Host(null, []);
        OwnScenes.MarkSeen(arrival, Citadel);
        Assert.True(OwnScenes.Unseen(arrival, Gate));
    }

    [Fact]
    public void A_save_shared_before_counts_what_was_set_as_seen_by_everyone_new_friends_included() {
        var friend = new List<string>();
        var host = Host(null, [friend], Gate);

        Assert.False(OwnScenes.Unseen(host, Gate));
        Assert.False(OwnScenes.Unseen(friend, Gate));
        Assert.False(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), Gate));
        Assert.True(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), Citadel));
    }

    [Fact]
    public void A_save_never_shared_has_a_new_friend_see_what_the_host_saw_alone() {
        var host = Host(null, [], Gate, Citadel);

        Assert.False(OwnScenes.Unseen(host, Gate));
        Assert.True(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), Gate));

        // and it stays so at the next host start, with that friend's store there
        var friend = OwnScenes.ForNewFriend(host);
        Host(host, [friend], Gate, Citadel);
        Assert.True(OwnScenes.Unseen(friend, Gate));
        Assert.True(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), Gate));
    }

    [Fact]
    public void The_hosts_own_store_does_not_count_as_a_friend() {
        var stores = new Dictionary<string, int> { ["host"] = 1, ["friend"] = 2 };

        Assert.Equal([2], OwnScenes.OfFriends(stores, "host"));
        stores.Remove("friend");
        Assert.Empty(OwnScenes.OfFriends(stores, "host"));
    }

    [Fact]
    public void A_shared_saves_ruling_stands_when_it_is_hosted_again() {
        var friend = new List<string>();
        var host = Host(null, [friend], Gate);
        var late = OwnScenes.ForNewFriend(host);

        Host(host, [friend, late], Gate);

        Assert.False(OwnScenes.Unseen(late, Gate));
        Assert.False(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), Gate));
    }

    [Fact]
    public void A_restored_older_host_save_still_counts_as_shared_before() {
        // decided on this version with an old friend and a new one; the host's game save is then an older copy, without its list
        var friend = new List<string>();
        var late = OwnScenes.ForNewFriend(Host(null, [friend], Gate));

        var host = Host(null, [friend, late], Gate);

        foreach (var own in new[] { host, friend, late, OwnScenes.ForNewFriend(host) }) Assert.False(OwnScenes.Unseen(own, Gate));
    }

    [Fact]
    public void A_friend_of_this_version_does_not_make_an_unsaved_host_list_count_as_shared_before() {
        // hosted alone before; a friend joined, and the host's game went down before it saved its own entries
        var friend = OwnScenes.ForNewFriend(Host(null, [], Gate));

        var host = Host(null, [friend], Gate);

        Assert.False(OwnScenes.Unseen(host, Gate));
        Assert.True(OwnScenes.Unseen(friend, Gate));
        Assert.True(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), Gate));
    }

    [Fact]
    public void A_scene_a_friend_saw_while_the_host_was_elsewhere_stays_unseen_for_the_host() {
        var friend = new List<string>();
        var host = Host(null, [friend]);
        OwnScenes.MarkSeen(friend, Citadel);

        Host(host, [friend], Citadel);

        Assert.True(OwnScenes.Unseen(host, Citadel));
        Assert.False(OwnScenes.Unseen(friend, Citadel));
        Assert.True(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), Citadel));
    }

    [Fact]
    public void A_scene_the_host_saw_alone_between_two_nights_is_unseen_for_a_returning_friend() {
        var host = new List<string>();
        OwnScenes.MarkSeen(host, Citadel);  // played alone, before 0.7.3 hosted this save
        var friend = new List<string>();    // stored by an earlier version: no entry

        Host(host, [friend], Citadel);

        Assert.True(OwnScenes.Unseen(friend, Citadel));
        Assert.False(OwnScenes.Unseen(host, Citadel));
    }

    [Fact]
    public void A_world_put_back_to_before_the_scene_has_nobody_seen_it() {
        var friend = new List<string>();
        var host = Host(null, [friend]);
        OwnScenes.MarkSeen(friend, Citadel);

        Host(host, [friend]);

        Assert.True(OwnScenes.Unseen(friend, Citadel));
    }

    [Fact]
    public void A_player_without_entries_sees_the_shared_value() {
        Assert.False(OwnScenes.Unseen(null, Gate));
        Assert.False(OwnScenes.Unseen([], Gate));
        Assert.False(OwnScenes.Unseen(["Some_Boss_Scene"], Gate));
    }

    [Fact]
    public void Entries_do_not_pile_up_and_others_stay() {
        var host = new List<string> { "Some_Boss_Scene" };
        Host(host, []);
        var once = host.Count;
        OwnScenes.MarkSeen(host, Citadel);
        OwnScenes.MarkSeen(host, Citadel);
        Host(host, [], Citadel);

        Assert.Equal(once, host.Count);
        Assert.Contains("Some_Boss_Scene", host);
    }

    [Fact]
    public void A_value_that_is_no_scene_of_this_list_is_never_unseen_or_marked() {
        var host = Host(null, []);
        var before = host.Count;

        Assert.False(OwnScenes.MarkSeen(host, "hasDash"));

        Assert.Equal(before, host.Count);
        Assert.False(OwnScenes.Unseen(host, "hasDash"));
    }

    [Fact]
    public void Marking_tells_whether_it_changed_anything() {
        var host = Host(null, []);
        Assert.True(OwnScenes.MarkSeen(host, Citadel));
        Assert.False(OwnScenes.MarkSeen(host, Citadel));
    }

    [Theory]
    [InlineData("laceMeetCitadel")]
    [InlineData("encounteredLaceBlastedBridge")]
    public void Laces_two_meetings_are_each_players_own_and_an_older_shared_save_counts_them_as_seen(string lace) {
        // a save 0.7.3 hosted with a friend: both have their entries for its scenes, none for hers
        var host = new List<string> { "seen:" + Gate, "seen:" + Citadel };
        var friend = new List<string> { "unseen:" + Gate, "unseen:" + Citadel };
        OwnScenes.AtHostStart(host, [friend], _ => true);
        Assert.False(OwnScenes.Unseen(host, lace) || OwnScenes.Unseen(friend, lace));
        Assert.False(OwnScenes.Unseen(OwnScenes.ForNewFriend(host), lace));
        Assert.True(OwnScenes.Unseen(friend, Gate));

        Assert.True(OwnScenes.IsScene(lace));
        Assert.True(OwnScenes.Unseen(OwnScenes.ForNewFriend([]), lace));
        var own = OwnScenes.ForNewFriend([]);
        Assert.True(OwnScenes.MarkSeen(own, lace));
        Assert.False(OwnScenes.Unseen(own, lace));
        Assert.True(OwnScenes.Unseen(own, Citadel));
    }
}
