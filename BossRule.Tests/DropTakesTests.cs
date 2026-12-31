using BossRule;
using Xunit;

namespace BossRule.Tests;

public class DropTakesTests {
    [Fact]
    public void The_first_take_of_a_drop_counts_and_a_second_does_not() {
        var takes = new DropTakes();
        Assert.True(takes.Take("Bone_04", "Rock Roller_item_Rock Rollers"));
        Assert.False(takes.Take("Bone_04", "Rock Roller_item_Rock Rollers"));
    }

    [Fact]
    public void Drops_of_other_enemies_or_rooms_count_apart() {
        var takes = new DropTakes();
        Assert.True(takes.Take("Bone_04", "Rock Roller_item_Rock Rollers"));
        Assert.True(takes.Take("Bone_04", "Rock Roller (1)_item_Rock Rollers"));
        Assert.True(takes.Take("Bone_06", "Rock Roller_item_Rock Rollers"));
    }

    // (0.7.2 story, NOTES 3314) the host's game keeps one server part for its whole life: a second save hosted in it lost
    // the pickups taken in the first
    [Fact]
    public void The_takes_start_empty_again_after_a_clear() {
        var takes = new DropTakes();
        Assert.True(takes.Take("Tut_01b", "moss_berry_fruit"));
        takes.Clear();
        Assert.True(takes.Take("Tut_01b", "moss_berry_fruit"));
        Assert.False(takes.Take("Tut_01b", "moss_berry_fruit"));
    }

    // (0.7.4) Bone_04's two Pilgrims 01, and one of them killed again on a later visit
    [Fact]
    public void A_body_s_item_counts_once_for_each_kill() {
        var takes = new DropTakes();
        Assert.True(takes.Take("", BodyRule.Id("Bone_04", 5, "12")));
        Assert.False(takes.Take("", BodyRule.Id("Bone_04", 5, "12")));
        Assert.True(takes.Take("", BodyRule.Id("Bone_04", 5, "13")));
        Assert.True(takes.Take("", BodyRule.Id("Bone_04", 6, "12")));
        Assert.True(BodyRule.Is(BodyRule.Id("Bone_04", 5, "12")));
        Assert.False(BodyRule.Is("Rock Roller_item_Rock Rollers"));
    }
}
