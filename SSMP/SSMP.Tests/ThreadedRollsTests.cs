using SSMP.Game.Client.Save;
using Xunit;

namespace SSMP.Tests;

public class ThreadedRollsTests {
    // (0.6) the room's scene host rolls Bone_18's Pilgrim 05 and shares it
    [Fact]
    public void The_scene_host_rolls() =>
        Assert.Equal(ThreadedRolls.Step.Roll, ThreadedRolls.Of(saved: false, roleKnown: true, sceneHost: true, heldFor: 0f));

    // the friend's game, entering with the host: its own roll must not win, it waits for the host's
    [Fact]
    public void Another_game_holds_for_the_hosts_roll() {
        Assert.Equal(ThreadedRolls.Step.Hold, ThreadedRolls.Of(false, true, false, 0.3f));
        Assert.Equal(ThreadedRolls.Step.Hold, ThreadedRolls.Of(false, false, false, 0.3f));
    }

    // a saved roll (the host's arrived, or this game's from before) is read, scene host or not
    [Fact]
    public void A_saved_roll_is_read() {
        Assert.Equal(ThreadedRolls.Step.Read, ThreadedRolls.Of(true, false, false, 0f));
        Assert.Equal(ThreadedRolls.Step.Read, ThreadedRolls.Of(true, true, true, 0f));
    }

    // no roll came (the scene host had it saved before it joined): this game rolls its own, as before
    [Fact]
    public void A_hold_ends_in_its_own_roll() =>
        Assert.Equal(ThreadedRolls.Step.Alone, ThreadedRolls.Of(false, true, false, ThreadedRolls.HoldSeconds));

    // an SSMP copy reads its original's roll
    [Fact]
    public void A_copy_rolls_under_its_originals_name() {
        Assert.Equal("Pilgrim 05", ThreadedRolls.KeyName("Pilgrim 05(Clone)"));
        Assert.Equal("Pilgrim 05", ThreadedRolls.KeyName("Pilgrim 05"));
    }

    // (1g) a roll made here as scene host goes out at the next watch
    [Fact]
    public void A_roll_made_here_is_due() => Assert.Null(ThreadedRolls.WatchedAt(true, false, true));

    // Dust_02's second Roachfeeder Tall (2) reads the first's roll before the watch: it stays due, or it never goes out
    [Fact]
    public void A_second_enemy_reading_an_unsent_roll_keeps_it_due() =>
        Assert.Null(ThreadedRolls.WatchedAt(false, true, true));

    // a roll read with none waiting is watched at its value (nothing to send)
    [Fact]
    public void A_read_roll_is_watched_at_its_value() => Assert.Equal(false, ThreadedRolls.WatchedAt(false, false, false));
}
