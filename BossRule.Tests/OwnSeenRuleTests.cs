using System.Collections.Generic;
using BossRule;
using SSMP.Game;
using Xunit;

namespace BossRule.Tests;

public class OwnSeenRuleTests {
    private const string Gate = "SeenLastJudgeGateOpen";
    private const string Citadel = "visitedCitadel";
    private static readonly List<string> NewFriend = OwnScenes.ForNewFriend([]);

    [Fact]
    public void The_gate_and_the_arrival_are_hidden_from_a_player_who_has_not_seen_them() {
        Assert.True(OwnSeenRule.HidesFromFsm(NewFriend, "Coral_Judge_Arena", "Boss Scene", Gate, "left1", false));
        Assert.True(OwnSeenRule.HidesFromFsm(NewFriend, "Coral_Judge_Arena", "Boss Scene", Citadel, "left1", false));
        Assert.Equal(Citadel, OwnSeenRule.HidesFromLoader(NewFriend, "City_Lace_cutscene", false));
        Assert.Equal("SeenBelltownCutscene", OwnSeenRule.HidesFromLoader(NewFriend, "Belltown_cutscene", false));
    }

    [Fact]
    public void Bellharts_own_half_for_after_the_scene_stays_off_for_a_player_who_has_not_seen_it() {
        // else its title came up as the film began, and the scene waited for good for the title it then never got
        const string bell = "SeenBelltownCutscene";
        Assert.Equal(bell, OwnSeenRule.HidesFromSwitch(NewFriend, "Belltown", "Cutscene States", "left1", false));
        Assert.Null(OwnSeenRule.HidesFromSwitch(NewFriend, "Belltown", "Town States", "left1", false));
        Assert.Null(OwnSeenRule.HidesFromSwitch(NewFriend, "Belltown_07", "Cutscene States", "left1", false));
        Assert.Null(OwnSeenRule.HidesFromSwitch(NewFriend, "Belltown", "Cutscene States", "left1", true));
        var own = new List<string>(NewFriend);
        OwnScenes.MarkSeen(own, bell);
        Assert.Null(OwnSeenRule.HidesFromSwitch(own, "Belltown", "Cutscene States", "left1", false));
    }

    [Fact]
    public void The_bays_chapel_stands_for_a_player_who_comes_down_to_it_and_has_not_seen_the_opening() {
        const string bay = "bayIntroSequenceCompleted";
        Assert.Equal(bay, OwnSeenRule.HidesFromSwitch(NewFriend, "Bay_02", "Chapel States", "top1", false));
        // up from the bay the chapel would stand in the way; in Act 3 the bay is as in the game alone
        Assert.Null(OwnSeenRule.HidesFromSwitch(NewFriend, "Bay_02", "Chapel States", "bot1", false));
        Assert.Equal(bay, OwnSeenRule.HidesFromSwitch(NewFriend, "Bay_02", "Chapel States", "top1", true));
        var own = new List<string>(NewFriend);
        OwnScenes.MarkSeen(own, bay);
        Assert.Null(OwnSeenRule.HidesFromSwitch(own, "Bay_02", "Chapel States", "top1", false));
    }

    [Fact]
    public void Nothing_is_hidden_once_seen() {
        var own = new List<string>(NewFriend);
        OwnScenes.MarkSeen(own, Gate);

        Assert.False(OwnSeenRule.HidesFromFsm(own, "Coral_Judge_Arena", "Boss Scene", Gate, "left1", false));
        Assert.Null(OwnSeenRule.HidesFromLoader(own, "City_Lace_cutscene", false));
    }

    [Fact]
    public void Doors_quests_and_enemies_read_the_shared_value() {
        Assert.False(OwnSeenRule.HidesFromFsm(NewFriend, "Coral_10", "Gate Quest Ender", Gate, "left1", false));
        Assert.False(OwnSeenRule.HidesFromFsm(NewFriend, "Coral_Judge_Arena", "Boss Scene", "defeatedLastJudge", "left1", false));
        Assert.Null(OwnSeenRule.HidesFromLoader(NewFriend, "Bellway_Centipede_additive", false));
        Assert.Null(OwnSeenRule.HidesFromLoader(NewFriend, null, false));
    }

    [Fact]
    public void The_gate_is_open_for_a_player_who_comes_from_behind_it() =>
        Assert.False(OwnSeenRule.HidesFromFsm(NewFriend, "Coral_Judge_Arena", "Boss Scene", Gate, "right1", false));

    [Fact]
    public void Nothing_is_hidden_in_act_3() {
        // the gate's script leaves the gate shut there for a player who has not seen it open
        Assert.False(OwnSeenRule.HidesFromFsm(NewFriend, "Coral_Judge_Arena", "Boss Scene", Gate, "left1", true));
        Assert.Null(OwnSeenRule.HidesFromLoader(NewFriend, "City_Lace_cutscene", true));
    }

    [Fact]
    public void A_player_who_saw_a_scene_is_not_pulled_into_it() {
        var seen = new List<string>(NewFriend);
        OwnScenes.MarkSeen(seen, Gate);

        Assert.True(OwnSeenRule.Saw(seen, [Gate, "visitedGrandGate"], _ => true));
        Assert.False(OwnSeenRule.Saw(NewFriend, [Gate, "visitedGrandGate"], _ => true));
        Assert.False(OwnSeenRule.Saw(seen, [Gate], _ => false));             // the first time, nobody has
        Assert.False(OwnSeenRule.Saw(seen, ["visitedGrandGate"], _ => true)); // no scene of the list
        Assert.True(OwnSeenRule.Saw(null, [Gate], _ => true));               // no entry: the shared value counts
    }

    [Fact]
    public void The_catalogs_gate_and_arrival_name_their_values() {
        var catalog = CutsceneCatalog.Load(System.IO.File.ReadAllText(
            System.IO.Path.Combine("..", "..", "..", "..", "BossRule", "cutscenes.json")));
        Assert.Contains(Gate, Assert.Single(catalog, e => e.Name == "judge_gate").Values!);
        Assert.Contains(Citadel, Assert.Single(catalog, e => e.Name == "citadel_arrival").Values!);
    }
}
