using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

// (coop, 0.7 hits) a replayed landed hit always has a source: the game's Hit reads it unguarded
public class MissedHitSourceTests {
    [Fact]
    public void With_another_player_in_the_room_the_hit_comes_from_them() {
        var standInMade = false;
        Assert.Equal("the friend", MissedHitSource.Of("the friend", () => {
            standInMade = true;
            return "stand-in";
        }));
        Assert.False(standInMade);
    }

    // the mini PC's boss read: "(coop) hit: Mitefly (2)(Clone) from none", the hitter's game gone from the room
    [Fact]
    public void With_no_other_player_left_it_comes_from_the_stand_in() =>
        Assert.Equal("stand-in", MissedHitSource.Of<string>(null, () => "stand-in"));
}
