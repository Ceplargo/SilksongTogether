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

    [Theory]
    // (0.7.4) a first visitor who lost the connection after the title comes back with the area set, the value not
    [InlineData("Belltown_cutscene", false, true, true)]
    [InlineData("Belltown_cutscene", true, true, true)]
    [InlineData("Belltown_cutscene", true, false, true)]  // the host's own save, played alone: missed, as before
    [InlineData("Belltown_cutscene", false, false, false)]  // the game's own
    [InlineData("City_Lace_cutscene", true, true, true)]
    [InlineData("City_Lace_cutscene", false, true, false)]  // it waits for no title
    [InlineData("Belltown", false, true, false)]
    public void The_film_that_waits_for_its_title_gets_it(string scene, bool set, bool inSession, bool expected) =>
        Assert.Equal(expected, OwnSeenRule.BringsTitle(NewFriend, scene, _ => set, false, inSession));

    [Fact]
    public void The_film_that_waits_for_its_title_gets_it_whatever_the_players_own_entries_say() {
        var seen = new List<string>(NewFriend);
        OwnScenes.MarkSeen(seen, "SeenBelltownCutscene");
        // the title's object is in the film's own scene, which the room loads only when the film plays
        Assert.True(OwnSeenRule.BringsTitle(seen, "Belltown_cutscene", _ => false, false, true));
        Assert.True(OwnSeenRule.BringsTitle(null, "Belltown_cutscene", _ => false, false, true));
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

    private const string Load = "Pause", Ride = "Door Entry", Talk = "Talk Dlg"; // the wreck's script: as the room loads, as the passenger wakes, at the talk

    [Fact]
    public void Who_rides_down_in_the_diving_bell_gets_Ballows_full_line_once() {
        var line = new WreckLine();
        var save = new object();
        line.Read(Load, save);
        Assert.False(line.Due); // the shared value counts until the ride is known
        line.Read(Ride, save);
        Assert.True(line.Due);
        Assert.False(line.Take("Start", save)); // the same script's getting up picks its animation by the same kind of step
        Assert.True(line.Take(Talk, save));
        Assert.False(line.Due);
        Assert.False(line.Take(Talk, save)); // the second talk
    }

    [Fact]
    public void Who_walks_into_the_wreck_gets_the_shared_line() {
        var line = new WreckLine();
        var save = new object();
        line.Read(Load, save);
        Assert.False(line.Take(Talk, save));
        line.Read(Ride, save); // rode down, left without a talk and came back by the door
        line.Read(Load, save);
        Assert.False(line.Due);
        Assert.False(line.Take(Talk, save));
    }

    [Fact]
    public void Who_has_heard_it_and_rides_again_gets_the_short_line_but_not_in_another_save() {
        var line = new WreckLine();
        var save = new object();
        line.Read(Ride, save);
        Assert.True(line.Take(Talk, save));
        line.Read(Load, save);
        line.Read(Ride, save);
        Assert.False(line.Due);
        line.Read(Ride, new object());
        Assert.True(line.Due);
    }

    private const string LaceHalls = "laceMeetCitadel", LaceSteps = "encounteredLaceBlastedBridge";

    private static bool ReadsNotYet(List<string> own, string room, string owner, string value, bool act3, params string[] set) =>
        OwnSeenRule.HidesFromRead(own, room, owner, value, v => System.Array.IndexOf(set, v) >= 0, act3);

    [Theory]
    [InlineData("Song_05", "Lace Scene", LaceHalls)]
    [InlineData("Song_20", "Lace Scene", LaceHalls)]
    [InlineData("Song_20", "Area Title Controller", LaceHalls)] // the title for after the scene, which brings its own
    [InlineData("Song_20", "March Group", null)]
    [InlineData("Song_19", "Lace Scene", null)]
    public void Lace_waits_in_the_Citadels_halls_for_a_player_who_has_not_met_her(string room, string owner, string? value) {
        Assert.Equal(value, OwnSeenRule.HidesFromObject(NewFriend, room, owner, LaceHalls, false));
        Assert.Null(OwnSeenRule.HidesFromObject(NewFriend, room, owner, "citadelWoken", false)); // the Citadel stays awake
        Assert.Null(OwnSeenRule.HidesFromObject(NewFriend, room, owner, LaceHalls, true));
        var own = new List<string>(NewFriend);
        OwnScenes.MarkSeen(own, LaceHalls);
        Assert.Null(OwnSeenRule.HidesFromObject(own, room, owner, LaceHalls, false));
    }

    [Theory]
    [InlineData("Coral_19", "Encounter Scene Control")]
    [InlineData("Dust_01", "Lace Encounter Control")]
    public void Lace_waits_at_the_Blasted_Steps_for_a_player_who_missed_her_there(string room, string owner) {
        Assert.True(ReadsNotYet(NewFriend, room, owner, LaceSteps, false, LaceSteps));
        Assert.True(ReadsNotYet(NewFriend, room, owner, LaceHalls, false, LaceSteps, LaceHalls)); // met there by others alone
        Assert.False(ReadsNotYet(NewFriend, room, owner, "encounteredLace1", false, LaceSteps)); // a fight is everyone's
        Assert.False(ReadsNotYet(NewFriend, room, "Boss Scene", LaceSteps, false, LaceSteps));
        Assert.False(ReadsNotYet(NewFriend, room, owner, LaceSteps, true, LaceSteps));
        var own = new List<string>(NewFriend);
        OwnScenes.MarkSeen(own, LaceHalls); // the player's own meeting in the halls ends it, as alone
        Assert.False(ReadsNotYet(own, room, owner, LaceHalls, false, LaceSteps, LaceHalls));
        own = new List<string>(NewFriend);
        OwnScenes.MarkSeen(own, LaceSteps);
        Assert.False(ReadsNotYet(own, room, owner, LaceSteps, false, LaceSteps));
        Assert.False(ReadsNotYet(own, room, owner, LaceHalls, false, LaceSteps, LaceHalls));
    }

    [Fact]
    public void A_meeting_at_the_Blasted_Steps_the_group_never_had_does_not_begin_late() =>
        // her script there takes her out of the Deep Docks for everyone
        Assert.False(ReadsNotYet(NewFriend, "Coral_19", "Encounter Scene Control", LaceHalls, false, LaceHalls));

    [Fact]
    public void Lace_met_again_in_the_halls_begins_no_quest_a_second_time() {
        Assert.False(OwnSeenRule.BeginsQuest("Lace NPC Citadel Meet", v => v == LaceHalls));
        Assert.True(OwnSeenRule.BeginsQuest("Lace NPC Citadel Meet", _ => false)); // the first meeting
        Assert.True(OwnSeenRule.BeginsQuest("Boss Scene", _ => true));
    }

    [Theory] // 0.7.4: the Pirate Captain's shrine, NOTES 4411
    [InlineData("Bay_Treasure_Island", "Crest Get Shrine Return", "door_memoryEnd", true)]
    [InlineData("Bay_Treasure_Island", "Crest Get Shrine Return", "door_arrive", false)]
    [InlineData("Bay_Treasure_Island", "Crest Get Shrine Return", "", false)] // back on the bench, or a join
    [InlineData("Bay_Treasure_Island", "Crest Get Shrine", "door_memoryEnd", false)] // the shrine in him
    [InlineData("Ant_19", "Crest Get Shrine", "door_memoryEnd", false)] // another crest's, taken back together
    public void The_captains_shrine_gives_a_later_player_their_hero_back(string room, string owner, string entry, bool hidden) =>
        Assert.Equal(hidden, OwnSeenRule.HidesCrest(room, owner, entry));
}
