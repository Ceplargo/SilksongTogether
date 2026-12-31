using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class HitRangesTests {
    [Fact]
    public void A_levers_hit_range_is_no_talk_range() {
        Assert.True(HitRanges.IsLevers("Can Hit Range"));
        // Shakra's own ranges (0.3.21): a friend walking up must not start her meeting in every game
        Assert.False(HitRanges.IsLevers("Hero Range"));
        Assert.False(HitRanges.IsLevers("Attack Range"));
    }

    [Fact]
    public void A_one_way_walls_range_is_a_hit_range_by_the_wall_it_belongs_to() {
        // Bay_Fort_08's wall stands under the crest's shrine, an NPC, in the visit that takes the crest
        Assert.True(HitRanges.IsOneWayWalls("Hero Range", "break_floor"));
        Assert.False(HitRanges.IsOneWayWalls("Hero Range", null));  // Shakra's own, of the same name
        Assert.False(HitRanges.IsOneWayWalls("Attack Range", "break_floor"));
    }

    [Fact]
    public void The_sleeping_Pinstress_is_near_enough_to_hit_for_any_player() {
        Assert.True(HitRanges.IsSleepers("CanHit Range"));
        Assert.False(HitRanges.IsSleepers("Can Hit Range"));  // a lever's
    }

    [Fact]
    public void Only_a_breakable_walls_count_is_a_hit_range() {
        Assert.True(HitRanges.IsWalls("breakable_wall_v2"));
        // the Pale Nails and the map poles count by the same action
        Assert.False(HitRanges.IsWalls("Control"));
        Assert.False(HitRanges.IsWalls("Behaviour"));
    }
}
