using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

// (0.7 hits, NOTES 2650) an empty target field becomes a player only where empty stands for the hero
public class TargetVariablesTests {
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Hero")]
    [InlineData("target")]
    [InlineData("Current Target")]
    public void An_unbound_field_and_the_hero_holders_empty_stand_for_the_hero(string? name) =>
        Assert.True(TargetVariables.EmptyMeansHero(name));

    [Theory]
    [InlineData("Escape Point")]
    [InlineData("Next Point")]
    [InlineData("Home")]
    public void Another_named_variable_empty_is_no_one(string name) =>
        Assert.False(TargetVariables.EmptyMeansHero(name));

    [Theory]
    [InlineData("GetXDistance", "Control", "Citadel Bat", true)]
    [InlineData("CheckFacingTarget", "Control", "Citadel Bat Large L", true)]
    [InlineData("CheckFacingTarget", "Control", "Citadel Bat (2)(Clone)", true)]
    [InlineData("GetXDistance", "Flap", "Citadel Bat", false)] // another FSM of the bat's
    [InlineData("GetXDistance", "Control", "Lace Boss1", false)] // another enemy keeps its own game's hero
    [InlineData("GetYDistance", "Control", "Citadel Bat", false)]
    public void A_bats_three_tests_of_its_target_read_one_player(string action, string fsm, string owner, bool aims) =>
        Assert.Equal(aims, TargetVariables.AimsBatCheck(action, fsm, owner));

    [Fact]
    public void A_field_left_empty_is_told_once_per_action_and_field_in_a_room_and_built_only_then() {
        object chase = new(), wander = new(), target = new();
        var built = 0;
        string Line(int n) {
            built++;
            return $"line {n}";
        }

        Assert.Equal("line 1", TargetVariables.LineOnce(5, 5, chase, target, 1, Line));
        Assert.Null(TargetVariables.LineOnce(5, 5, chase, target, 2, Line)); // a second pass builds no line
        Assert.Equal(1, built);
        Assert.Equal("line 3", TargetVariables.LineOnce(5, 5, wander, target, 3, Line));
        Assert.Equal("line 4", TargetVariables.LineOnce(6, 6, chase, target, 4, Line)); // another room
        Assert.Equal("line 5", TargetVariables.LineOnce(5, 5, chase, target, 5, Line)); // back again
        Assert.Equal(4, built);
    }

    [Fact]
    public void Two_scenes_enemies_in_one_room_alternating_are_each_told_once() {
        object boss = new(), roomEnemy = new(), target = new();
        var built = 0;
        string Line(int n) {
            built++;
            return $"line {n}";
        }

        // a boss scene loaded beside the room's own: both pass the rule each frame, the active room the same
        for (var frame = 0; frame < 5; frame++) {
            TargetVariables.LineOnce(7, 8, boss, target, frame, Line);
            TargetVariables.LineOnce(7, 7, roomEnemy, target, frame, Line);
        }

        Assert.Equal(2, built);
    }
}
