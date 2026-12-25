using Xunit;

namespace BossRule.Tests;

/// <summary>
/// A respawn in the room the hero died in loads it again under its own name, which BossRule's follows took for the same
/// room: a bench bell struck after it rang in the striker's game only (a test PC, 2026-12-23).
/// </summary>
public class RoomAgainRuleTests {
    [Fact]
    public void A_room_loaded_after_itself_is_that_room_again() {
        var rule = new RoomAgainRule();
        Assert.False(rule.Again("Bone_01c"));
        Assert.True(rule.Again("Bone_01c"));
        Assert.True(rule.Again("Bone_01c")); // and at the next death there
    }

    [Fact]
    public void A_walk_to_another_room_and_back_is_no_reload() {
        var rule = new RoomAgainRule();
        Assert.False(rule.Again("Bone_01c"));
        Assert.False(rule.Again("Bone_01"));
        Assert.False(rule.Again("Bone_01c"));
    }
}
