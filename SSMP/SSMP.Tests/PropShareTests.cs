using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// 0.7 hits (the project, 2026-12-07): Moorwing's slash and sickle hit Greymoor_05's pole and sign in one game
// only, and the Skull King's charge broke Bonetown's moss ball 3.3 s early in the other game: each copy hit props by
// its own box, 0.05 s behind its original
public class PropShareTests {
    [Fact]
    public void A_copys_hit_on_a_prop_is_passed_by() {
        Assert.True(PropShare.CopyPasses(true, true));
        Assert.False(PropShare.CopyPasses(true, false)); // an enemy or a lever: as before
        Assert.False(PropShare.CopyPasses(false, true)); // the scene host's original, or a player's own swing
    }

    [Fact]
    public void The_scene_hosts_original_sends_a_hit_its_prop_took() {
        Assert.True(PropShare.Sends(true, true, true));
        Assert.False(PropShare.Sends(true, true, false)); // the prop let it pass (a swing just hit, a broken one)
        Assert.False(PropShare.Sends(true, false, true));
        Assert.False(PropShare.Sends(false, true, true)); // not an original this game runs
    }

    [Fact]
    public void A_sent_hit_goes_to_the_nearest_prop_of_its_name() {
        var found = new[] { ("pole", 10f, 5f), ("sign", 11f, 5f), ("pole", 12f, 5f), ("pole", 30f, 5f) };
        Assert.Equal(2, PropShare.Pick(found, "pole", 12.4f, 5.3f));
        Assert.Equal(0, PropShare.Pick(found, "pole", 10.5f, 4f));
        Assert.Equal(1, PropShare.Pick(found, "sign", 10f, 5f)); // the pole nearer is another prop
        Assert.Equal(-1, PropShare.Pick(found, "pole", 20f, 5f)); // none within reach
        Assert.Equal(-1, PropShare.Pick(found, "globe", 10f, 5f));
    }

    // (0.7 hits, NOTES 2650) a sent prop hit always has a source: a Breakable's Hit reads it unguarded
    [Fact]
    public void A_prop_hit_comes_from_the_damagers_copy_when_there_is_one() =>
        Assert.Equal("the copy's slash", PropShare.SourceOf("the copy's slash", "the sign"));

    [Fact]
    public void With_no_copy_of_the_damager_here_it_comes_from_the_prop_itself() =>
        Assert.Equal("the sign", PropShare.SourceOf<string>(null, "the sign"));

    // (0.7 looks, fix 4(b)) Moorwing's sickle broke Greymoor_05's greymoor_breakable_plat in the host's game only
    // (015624): the platform's own Collision2dEvent (a Wall Breaker body on its terrain collider) sends BREAK, no hit
    [Fact]
    public void The_scene_hosts_collision_break_is_sent_when_its_event_moved_the_fsm() {
        Assert.True(PropShare.SendsCollision(true, true, "Wall Breaker"));
        Assert.False(PropShare.SendsCollision(false, true, "Wall Breaker")); // the event took no transition
        Assert.False(PropShare.SendsCollision(true, false, "Wall Breaker")); // no original of this game's touched it
    }

    // (the project, 2026-12-12) the hooks fire for every Collision2dEvent and Collision2dEventLayer: 3927 enter
    // listeners of other tags in the rooms' dumps, many on enemies' and bosses' own FSMs, which SSMP drives in the
    // other games from the host's state; only a Wall Breaker listener (the 7 breakable platforms) is sent
    [Fact]
    public void Only_a_wall_breaker_listeners_break_is_sent() {
        Assert.False(PropShare.SendsCollision(true, true, ""));
        Assert.False(PropShare.SendsCollision(true, true, "Player"));
        Assert.False(PropShare.SendsCollision(true, true, "Extra Tag"));
        Assert.False(PropShare.SendsCollision(true, true, null));
    }

    [Fact]
    public void A_sent_collision_break_is_taken_only_in_the_state_it_left() {
        Assert.True(PropShare.TakesCollision("Idle", "Idle"));
        Assert.False(PropShare.TakesCollision("Broken", "Idle")); // this game's own collision already broke it
        Assert.False(PropShare.TakesCollision("PD?", "Idle"));
    }
}
