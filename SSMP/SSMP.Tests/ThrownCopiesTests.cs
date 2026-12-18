using SSMP.Game.Client.Entity.Component;
using Xunit;

public class ThrownCopiesTests {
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
}
