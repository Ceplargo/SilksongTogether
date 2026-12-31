using SSMP.Game.Client.Entity.Component;
using Xunit;

public class ThrownCopiesTests {
    // 0.7.1 looks: the follow and the spears' own animation set each other's parts back in turn, a clatter at each
    [Theory]
    [InlineData("Hunter_Queen_ground_spear_set(Clone)", true)]
    [InlineData("Carmelita Sickle(Clone)", false)]
    public void Karmelitas_spear_rows_parts_are_its_own_animations(string name, bool own) =>
        Assert.Equal(own, ThrownCopies.OwnParts(name));

    // 0.7.4: the follow and the blast's animation set what is under it back in turn, in every frame (2026-12-29_145212-sweep:
    // 246 tries of its sound for the host's 12). All of it its own, each game's random wait showed (_155755: 0.55 s early)
    [Theory]
    [InlineData("First Weaver Bomb Blast(Clone)", "Audio Explosion", true)]
    [InlineData("First Weaver Bomb Blast(Clone)", "damager", true)]
    [InlineData("First Weaver Bomb Blast(Clone)", "Blast", false)] // when it goes off: the host's
    [InlineData("First Weaver Blast (3)(Clone)", "damager", false)] // as before
    public void What_a_First_Sinners_blast_holds_is_its_own_animations(string name, string part, bool own) =>
        Assert.Equal(own, ThrownCopies.OwnPart(name, part));

    [Theory] // its box came with the host's word, 0.18 s after its own picture where a hit froze the host's game alone
    [InlineData("First Weaver Bomb Blast(Clone)", true)] // (2026-12-29_160715-sweep-pair3)
    [InlineData("Dock Coal Spear(Clone)", false)] // as before
    [InlineData("Bone_Boulder BlueWhale(Clone)", false)]
    [InlineData("Abyss Bullet(Clone)", true)] // 2026-12-29's nine runs of Lost Lace: open up to 0.08 s late, or never
    public void A_First_Sinners_blast_hurts_as_its_own_picture_shows_it(string name, bool own) =>
        Assert.Equal(own, ThrownCopies.OwnBoxes(name));

    [Theory] // the host's word goes out as it bursts, before its animation has the box on, and held the friend's off
    [InlineData("Abyss Bullet(Clone)", "hero_damager", true)]
    [InlineData("Abyss Bullet(Clone)", "ring", true)]
    [InlineData("Abyss Bullet(Clone)", "Impact Effects", false)] // when it bursts: the host's
    [InlineData("Abyss Bullet(Clone)", "Idle Sprite", false)] // its flight too
    [InlineData("Swamp Bounce Pod Explosion(Clone)", "hero_damager", false)] // as before
    public void What_an_Abyss_Bullets_burst_holds_is_its_own_animations(string name, string part, bool own) =>
        Assert.Equal(own, ThrownCopies.OwnPart(name, part));

    [Theory] // the friend's copy of its blast was held off by the host's older word (2026-12-29_010904, _014842-pair2)
    [InlineData("Dock Coal Spear(Clone)", "Lava_Rock_Explode0001", true)]
    [InlineData("Dock Coal Spear(Clone)", "Explosion", false)] // when it bursts: the host's
    [InlineData("Rock Roller Bomb(Clone)", "Lava_Rock_Explode0001", false)] // as before
    public void A_coal_spears_blast_is_its_own_animations(string name, string part, bool own) =>
        Assert.Equal(own, ThrownCopies.OwnPart(name, part));

    // 0.7 looks (NOTES 2706): a late copy of the Last Judge's Flame Wave came from the pool unturned and faced the other
    // way (her game's wave at (0, 180, 180), the copy at (0, 0, 180))
    [Theory]
    [InlineData(0f, 180f, 0f, 0f)]
    [InlineData(0f, 0f, 0f, 180f)]
    [InlineData(180f, 0f, 0f, 0f)]
    public void A_late_copy_takes_the_scene_hosts_turn(float hostX, float hostY, float ownX, float ownY) =>
        Assert.Equal((hostX, hostY), ThrownCopies.LateTurn(hostX, hostY, ownX, ownY));

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    public void A_live_native_throw_gets_one_copy_even_after_the_first_update(bool first, bool hasCopy, bool expected) =>
        Assert.Equal(expected, ThrownCopies.NeedsCopy(first, hasCopy, false));

    // The whole-branch review (2026-11-05): a copy that ended itself here (it broke on the friend, or landed first) was
    // made again from the next update while the host's still flew; only one its parent took away is made again.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_copy_that_ended_itself_is_not_made_again(bool first) =>
        Assert.False(ThrownCopies.NeedsCopy(first, false, true));
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Only_a_recovered_throw_is_stopped_by_its_native_end(bool recovered, bool expected) =>
        Assert.Equal(expected, ThrownCopies.StopsAtNativeEnd(recovered));

    // 0.4 enemies Task 5: the friend's censer showed two reads past the Last Judge copy's Catch, the host's update that
    // put it away a frame or more behind her clip (censer_place, both merged plan2 runs of 2026-11-17)
    [Theory]
    [InlineData("Catch", true)]
    [InlineData("Throw Pull", false)]
    [InlineData(null, false)]
    public void A_boss_object_goes_as_the_copy_plays_its_catch(string? playing, bool expected) =>
        Assert.Equal(expected, ThrownCopies.EndsOnCatch(playing, "Catch"));

    // 0.6 enemies B (NOTES 1093): the scene host's thrown update came 0.2 s before the throw's replayed spawn, this
    // game made its own copy from the update, and the replay made a second (the Roachkeeper Chef's Maggot Blobs 8 for
    // 4, Trobbio's bombs 6 for 3 in the friend's game)
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void A_replayed_spawn_of_a_throw_already_copied_is_left_out(bool copiedFirst, bool expected) =>
        Assert.Equal(expected, ThrownCopies.SkipsReplay(copiedFirst));

    // 0.7.1 hits (NOTES 2828): Lost Lace's short ground tendrils, copied late, had ended when their spawn was sent again
    [Theory]
    [InlineData(0.19f)] // the recorded resend, after a round trip of 50 ms
    [InlineData(1.05f)] // one loss at the longest wait
    [InlineData(2.1f)] // two
    public void A_resent_spawn_of_a_throw_copied_late_is_known(float after) {
        var late = new LateCopies();
        late.Made(7, 100f);
        Assert.True(late.Takes(7, 100f + after));
    }

    [Fact]
    public void A_throw_not_copied_late_is_not_known() {
        var late = new LateCopies();
        late.Made(7, 100f);
        Assert.False(late.Takes(8, 100.1f));
    }

    // the scene host's numbers come round after 199 and start over at a host change: a new throw with it is made
    [Fact]
    public void The_numbers_next_throw_is_made_once_its_resend_came() {
        var late = new LateCopies();
        late.Made(7, 100f);
        late.Takes(7, 100.2f);
        Assert.False(late.Takes(7, 100.3f));
    }

    [Fact]
    public void The_numbers_next_throw_is_made_when_no_resend_ever_came() {
        var late = new LateCopies();
        late.Made(7, 100f);
        Assert.False(late.Takes(7, 100f + LateCopies.RemembersS + 0.1f));
    }

    [Fact]
    public void A_new_scene_hosts_throw_with_the_number_is_made() {
        var late = new LateCopies();
        late.Made(7, 100f);
        late.Clear();
        Assert.False(late.Takes(7, 100.1f));
    }

    [Fact]
    public void A_left_out_replay_stores_nothing_for_its_states_next_steps() {
        // (0.7.1 hits) the place step after it moved the tendril spawned before it into the arena: one too many
        Assert.Null(ThrownCopies.StoredAfterSkip("the spawn before"));
    }
}
