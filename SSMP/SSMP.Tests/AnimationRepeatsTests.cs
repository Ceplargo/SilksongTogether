using System.Linq;
using SSMP.Game.Client.Entity;
using SSMP.Networking;
using Xunit;
using Clip = SSMP.Networking.AnimationRepeats.Clip;

public class AnimationRepeatsTests {
    private static readonly Clip Antic = new(7, 3, 2, 4, 10);
    private static readonly Clip Charge = new(7, 4, 2, 4, 11);

    [Fact]
    public void A_clip_goes_in_three_sends_in_a_row_so_one_dropped_send_loses_nothing() {
        var repeats = new AnimationRepeats();
        repeats.Note(Antic);
        var sends = Enumerable.Range(0, 4).Select(_ => repeats.Due().ToList()).ToList();
        // the first send is the one lost (NOTES 1460: the Beastfly's Charge Antic); the next two still carry it
        Assert.Equal([Antic], sends[1]);
        Assert.Equal([Antic], sends[2]);
        Assert.Empty(sends[3]);
    }

    [Fact]
    public void A_newer_clip_of_the_body_replaces_the_one_still_repeating() {
        var repeats = new AnimationRepeats();
        repeats.Note(Antic);
        Assert.Equal([Antic], repeats.Due());
        repeats.Note(Charge);
        Assert.Equal([Charge], repeats.Due());
        Assert.Equal([Charge], repeats.Due());
        Assert.Equal([Charge], repeats.Due());
        Assert.Empty(repeats.Due());
    }

    [Fact]
    public void A_relayed_repeat_of_the_pending_clip_adds_no_sends() {
        var repeats = new AnimationRepeats();
        repeats.Note(Antic);
        repeats.Due();
        repeats.Note(Antic);
        repeats.Due();
        repeats.Due();
        Assert.Empty(repeats.Due());
    }

    [Fact]
    public void Each_body_repeats_its_own_clip() {
        var repeats = new AnimationRepeats();
        var other = Antic with { Id = 8 };
        repeats.Note(Antic);
        repeats.Note(other);
        Assert.Equal(new[] { Antic, other }.OrderBy(c => c.Id), repeats.Due().OrderBy(c => c.Id));
    }

    [Theory]
    [InlineData(4u, 11, 4u, 10, false, true)] // the next clip plays
    [InlineData(4u, 10, 4u, 10, false, false)] // a repeat must not restart the clip
    [InlineData(4u, 9, 4u, 10, false, false)] // an older number after a newer one
    [InlineData(4u, 0, 4u, -1, false, true)] // the first after the copy was set up
    [InlineData(5u, 0, 4u, 10, false, true)] // a new scene host's numbering
    [InlineData(0u, 1, 4u, 10, false, true)] // a late body's numbering (epoch 0 in the host's game) is never silenced
    [InlineData(4u, 9, 4u, 10, true, true)] // a late entry's catch-up plays the server's last clip
    public void A_copy_plays_only_a_newer_clip(uint epoch, ushort order, uint currentEpoch, int currentOrder,
        bool catchUp, bool plays) =>
        Assert.Equal(plays, EntityParenting.PlaysClip(epoch, order, currentEpoch, currentOrder, catchUp));
}
