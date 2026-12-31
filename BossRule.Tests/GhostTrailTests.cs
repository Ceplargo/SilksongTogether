using BossRule;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.4, Steel Soul with friends) A player dead for good goes from room to room after the friend they watch.</summary>
public class GhostTrailTests {
    private readonly GhostTrail _trail = new();

    [Fact]
    public void Stays_where_the_friend_is_and_goes_once_as_the_friend_goes() {
        _trail.Watch("Town", "Town", 3);
        Assert.Null(_trail.Next(0, "Town", false, "Town", 3));
        Assert.Equal("Bone_01", _trail.Next(1, "Town", false, "Bone_01", 4));
        Assert.Null(_trail.Next(1.1, "Town", false, "Bone_01", 4));
        Assert.Null(_trail.Next(3, "Bone_01", false, "Bone_01", 4));
    }

    [Fact]
    public void Goes_at_once_to_a_friend_in_another_room() {
        _trail.Watch("Town", "Bone_01", 1);
        Assert.Equal("Bone_01", _trail.Next(0, "Town", false, "Bone_01", 1));
    }

    [Fact]
    public void Loads_the_room_again_when_the_friend_left_it_and_came_back() {
        _trail.Watch("Town", "Town", 1);
        Assert.Equal("Town", _trail.Next(5, "Town", false, "Town", 3));  // word 2, another room, came while this game was busy
    }

    [Fact]
    public void Waits_while_this_game_changes_room_or_nothing_is_known() {
        _trail.Watch("Town", "", 0);
        Assert.Null(_trail.Next(0, "Town", false, "", 0));
        Assert.Null(_trail.Next(0, "Town", true, "Bone_01", 1));
        Assert.Equal("Bone_01", _trail.Next(1, "Town", false, "Bone_01", 1));
    }

    [Fact]
    public void Asks_again_when_it_has_not_come_there_in_time() {
        _trail.Watch("Town", "Bone_01", 1);
        _trail.Next(0, "Town", false, "Bone_01", 1);
        Assert.Null(_trail.Next(GhostTrail.LateS - 0.1, "Town", false, "Bone_01", 1));
        Assert.False(_trail.Late);
        Assert.Equal("Bone_01", _trail.Next(GhostTrail.LateS, "Town", false, "Bone_01", 1));
        Assert.True(_trail.Late);
        Assert.Null(_trail.Next(GhostTrail.LateS + 1, "Town", false, "Bone_01", 1));
    }
}
