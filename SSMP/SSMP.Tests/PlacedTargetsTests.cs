using SSMP.Game.Client.Entity;
using SSMP.Networking.Packet;
using Xunit;

namespace SSMP.Tests;

public class PlacedTargetsTests {
    [Fact]
    public void Lost_Laces_slam_tendrils_place_is_sent() =>
        // Boss Control's Slam Tendrils: no entity, not the hero, set once in her Slam state
        Assert.True(PlacedTargets.Sends(everyFrame: false, isHero: false, inRegistry: false));

    [Fact]
    public void An_every_frame_place_is_not() =>
        Assert.False(PlacedTargets.Sends(everyFrame: true, isHero: false, inRegistry: false));

    [Fact]
    public void The_heros_place_is_not() =>
        Assert.False(PlacedTargets.Sends(everyFrame: false, isHero: true, inRegistry: false));

    [Fact]
    public void An_entitys_place_is_not() =>
        Assert.False(PlacedTargets.Sends(everyFrame: false, isHero: false, inRegistry: true));

    [Fact]
    public void The_Cogwork_Dancers_blade_ball_goes_on_the_copys_own_dancer() =>
        Assert.True(PlacedTargets.OnOwnTarget(hangsOnTarget: true));

    [Fact]
    public void The_Dock_Guard_Slashers_projectile_goes_to_the_hosts_place() => // it lies in the room, not in his hand
        Assert.False(PlacedTargets.OnOwnTarget(hangsOnTarget: false));

    private static Packet Place(float x) {
        var packet = new Packet();
        packet.Write(x);
        return packet;
    }

    // (0.7.4) the Coral Hunter tries up to 100 spots a frame with its Aiming Cursor
    [Fact]
    public void An_object_placed_again_in_one_frame_goes_once_at_its_last_place() {
        var cursor = new object();
        var once = new PlacedOnce();
        var sent = Place(1f);
        Assert.False(once.GoesOver(cursor, 7, true, sent));
        Assert.True(once.GoesOver(cursor, 7, true, Place(2f)));
        Assert.True(once.GoesOver(cursor, 7, true, Place(3f)));
        Assert.Equal(Place(3f).ToArray(), sent.ToArray());
    }

    [Fact]
    public void Another_object_or_frame_or_a_word_between_goes_by_itself() {
        var (cursor, other) = (new object(), new object());
        var once = new PlacedOnce();
        var sent = Place(1f);
        once.GoesOver(cursor, 7, true, sent);
        Assert.False(once.GoesOver(other, 7, true, Place(2f)));
        Assert.False(once.GoesOver(cursor, 7, true, sent));
        Assert.False(once.GoesOver(cursor, 8, true, sent));
        Assert.False(once.GoesOver(null, 8, true, Place(4f))); // another action, sent after the place: it may need it there
        Assert.False(once.GoesOver(cursor, 8, true, Place(5f)));
        Assert.Equal(Place(1f).ToArray(), sent.ToArray());
    }

    [Fact]
    public void One_that_went_out_at_once_is_not_changed_after() {
        var cursor = new object();
        var once = new PlacedOnce();
        once.GoesOver(cursor, 7, false, Place(1f));
        Assert.False(once.GoesOver(cursor, 7, true, Place(2f)));
        Assert.False(once.GoesOver(cursor, 7, false, Place(3f)));
    }

    // (0.7.2) the Ant Trapper's leaps: SetPosition (0, -8) in Self, under Boss Scene
    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)] // a world place is one already
    [InlineData(true, false, true, false)] // another object's: the copy's variable may hold the original
    [InlineData(true, true, false, false)] // a child of the copy, or no enemy: local to the same parent in every game
    public void An_enemys_own_local_place_goes_as_a_world_place(bool self, bool ownObject, bool hasOwnCopy, bool asWorld) =>
        Assert.Equal(asWorld, PlacedTargets.AsWorld(self, ownObject, hasOwnCopy));
}
