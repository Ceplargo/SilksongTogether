using System;
using System.Linq;
using Xunit;

namespace BossRule.Tests;

/// <summary>(0.7.4, NOTES 4160) Which states of a room's script a player who comes in is put into, and what goes with them.</summary>
public class StartRuleTests {
    private static StartState State(string name, string actions, string to, string writes = "", string reads = "", bool own = true) =>
        new(name, Split(actions), Split(to), Split(writes), Split(reads), own);

    private static string[] Split(string text) => text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);

    // the Belltown Greeter, cut down: she walks to and fro, and talks when a player asks her to
    private static readonly StartState[] Greeter = [
        State("Init", "GetOwner", "Idle"),
        State("Idle", "BoolTest RandomWait Tk2dPlayAnimationWithEvents", "Walk Talk", "Wait_Time", "Met"),
        State("Walk", "SetVelocityByScale RandomWait", "Turn", "Speed"),
        State("Turn", "PlayAudioEvent FlipScaleOnExit Tk2dPlayAnimationWithEvents", "Idle"),
        State("Talk", "RunDialogue SetPlayerDataBool", "Idle", "Met"),
    ];

    [Fact]
    public void Only_the_states_that_go_round_by_themselves_are_entered() =>
        Assert.Equal(["Idle", "Turn", "Walk"], StartRule.Ring(Greeter).Order());

    [Theory]
    [InlineData("SpawnObjectFromGlobalPool")]
    [InlineData("SetPlayerDataBool")]
    [InlineData("SomethingNew")]
    public void One_action_off_the_list_keeps_its_state_out(string action) {
        var states = Greeter.Select(s => s.Name == "Turn" ? s with { Actions = [.. s.Actions, action] } : s).ToArray();
        Assert.Empty(StartRule.Ring(states));  // and the ring was through it
    }

    [Fact]
    public void A_state_that_moves_another_object_stays_out() =>
        Assert.Empty(StartRule.Ring([.. Greeter.Select(s => s.Name == "Walk" ? s with { OwnOnly = false } : s)]));

    // the switch for talk with her: a state that holds it is entered, unless what it switches is somebody else's
    [Fact]
    public void A_state_that_switches_her_own_talk_is_entered() {
        var states = Greeter.Select(s => s.Name == "Idle" ? s with { Actions = [.. s.Actions, "ActivateInteractible"] } : s).ToArray();
        Assert.Equal(["Idle", "Turn", "Walk"], StartRule.Ring(states).Order());
        Assert.Empty(StartRule.Ring([.. states.Select(s => s.Name == "Idle" ? s with { OwnOnly = false } : s)]));
        Assert.DoesNotContain("ActivateInteractibleComponent", StartRule.Allowed);
        Assert.DoesNotContain("ActivateInteractibleDelayed", StartRule.Allowed);
    }

    [Theory]
    [InlineData("Town/Greeter", true)]  // her own
    [InlineData("Town/Greeter/Talk", true)]  // a part of her
    [InlineData("Town", true)]  // what she is a part of
    [InlineData("Town/Lift lever", false)]
    [InlineData("Town/Smith/Talk", false)]
    [InlineData("Town/Greeter,Town/Smith", false)]  // hers and somebody else's
    [InlineData("Town/Greeter,Town/Greeter/Talk", false)]  // more than one: not looked at which
    [InlineData("", true)]  // nothing there to switch
    public void Only_her_own_talk_may_be_switched(string reached, bool own) {
        static string? Up(string path) => path.LastIndexOf('/') is > 0 and var at ? path.Substring(0, at) : null;
        Assert.Equal(own, StartRule.OwnTalk("Town/Greeter", reached.Split(',', StringSplitOptions.RemoveEmptyEntries), Up));
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]  // a talk is queued: switching it on would open it
    [InlineData(false, true, false, true)]  // somebody talks to her
    [InlineData(false, false, true, true)]  // the prompt is up: a press may come this moment
    public void A_player_at_her_keeps_her_as_she_is(bool queued, bool used, bool prompt, bool left) =>
        Assert.Equal(left, StartRule.InHand(queued, used, prompt));

    [Fact]
    public void A_ring_without_a_wait_or_without_a_pick_is_not_lined_up() {
        Assert.Empty(StartRule.Ring([State("A", "RandomFloat", "B"), State("B", "SetRotation", "A")]));
        Assert.Empty(StartRule.Ring([State("A", "Wait", "B"), State("B", "SetRotation", "A")]));
        Assert.Equal(2, StartRule.Ring([State("A", "RandomFloat", "B"), State("B", "Wait", "A")]).Count);
    }

    // one player has talked to her and the other has not: "Met" is not sent, and the two games are compared in it
    [Fact]
    public void What_a_talk_writes_too_stays_each_games_own() {
        var (sent, own) = StartRule.Variables(Greeter, StartRule.Ring(Greeter));
        Assert.Equal(["Speed", "Wait_Time"], sent);
        Assert.Equal(["Met"], own);
    }

    // worked out anew each time round: another state's use of it is no reason to leave the script alone
    [Fact]
    public void What_the_ring_only_writes_is_not_compared() {
        var states = Greeter.Select(s => s.Name == "Talk" ? s with { Writes = ["Met", "Speed"] } : s).ToArray();
        var (sent, own) = StartRule.Variables(states, StartRule.Ring(states));
        Assert.Equal(["Wait_Time"], sent);
        Assert.Equal(["Met"], own);
    }

    [Theory]
    [InlineData("BoolTest", "boolVariable", true, false, true)]
    [InlineData("RandomFloat", "storeResult", true, true, false)]
    [InlineData("CheckXPosition", "equalBool", true, true, false)]
    [InlineData("GetRotation", "zAngle", true, true, false)]
    [InlineData("FloatClamp", "floatVariable", true, true, true)]  // read, and written over
    [InlineData("EaseFloat", "floatVariable", true, true, false)]  // a hanging cage's sway: written over from the first frame
    [InlineData("EaseFloat", "fromValue", false, false, true)]
    [InlineData("FloatOperator", "float1", false, false, true)]
    [InlineData("SendRandomEventFair", "TrackingArray", true, true, true)]  // what came before decides the next
    [InlineData("RunDialogue", "Result", true, true, true)]
    [InlineData("GetAngleToTarget2D", "storeAngle", false, true, false)]  // a result the game doesn't mark as one
    public void A_variable_is_read_or_written_by_what_its_action_does(string action, string field, bool variable, bool writes, bool reads) =>
        Assert.Equal((writes, reads), StartRule.Uses(action, field, variable));

    // a cage's chain: its angle is looked up each frame, then turned, then used, so no game goes by an old one
    [Fact]
    public void What_a_state_writes_before_it_reads_is_not_read() {
        var (writes, reads) = StartRule.InOrder([("Angle", true, false), ("Angle", true, true), ("Angle", false, true), ("Start", false, true), ("Start", true, false)]);
        Assert.Equal(["Angle", "Start"], writes.Order());
        Assert.Equal(["Start"], reads);  // read first, written after
        Assert.Equal(["Count"], StartRule.InOrder([("Count", true, true)]).Reads);  // added to: what it was matters
    }

    [Theory]
    [InlineData("354.6469", "354.6472", true)]  // the same angle, worked out in two games
    [InlineData("66.1192", "268.8514", false)]
    [InlineData("0", "1", false)]
    [InlineData("True", "True", true)]
    [InlineData("True", "False", false)]
    [InlineData("1,2", "1,2.001", true)]
    [InlineData("1,2", "1", false)]
    public void Two_games_values_are_alike(string a, string b, bool alike) => Assert.Equal(alike, StartWord.Alike(a, b));

    [Fact]
    public void A_word_reads_back_as_it_was_written() {
        var word = new StartWord("Ann = Bee", -5, "Idle Sing") { Values = { ["v:a=b"] = "f1.5", ["r"] = StartWord.Numbers(1.23456f, -2f) } };
        var read = StartWord.Read(word.Text());
        Assert.NotNull(read);
        Assert.Equal(("Ann = Bee", -5, "Idle Sing"), (read.Asker, read.Script, read.State));
        Assert.Equal(word.Values, read.Values);
        Assert.Equal([1.2346f, -2f], StartWord.Floats(read.Values["r"]));
        Assert.Null(StartWord.Floats("1,x"));
        Assert.Null(StartWord.Read("Picks: Ann\t5:1"));
        Assert.Null(StartWord.Read("Starts: Ann\tzz\tIdle"));
    }
}
