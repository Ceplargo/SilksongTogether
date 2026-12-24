using Xunit;

namespace BossRule.Tests;

public class EndingRuleTests {
    // her Death Sequence's last states before each ending's scene change (Cradle_03's dump: To End Cinematic A and C)
    [Fact]
    public void Her_last_states_start_each_ending_elsewhere() {
        Assert.Equal(new EndingRule.Ending("Cinematic_Ending_C", "ENDING_C", "Act2SoulSnare", true),
            EndingRule.Elsewhere("silk_ending", "To End Cinematic C"));
        Assert.Equal(new EndingRule.Ending("Cinematic_Ending_A", "ENDING_A", "Act2Regular", false),
            EndingRule.Elsewhere("silk_ending", "To End Cinematic A"));
        Assert.True(EndingRule.ToEveryone("silk_ending", "To End Cinematic C"));
        Assert.True(EndingRule.ToEveryone("silk_ending", "To End Cinematic A"));
    }

    // (0.6 World B, 6b B) Lost Lace's ending: her Superjump Sequence's Transition To Ending (Abyss_Cocoon; it sets
    // Act3Ending and loads Cinematic_Ending_E, and queues no achievement or menu style of its own); a state of the same
    // name in another cutscene stays in its room
    [Fact]
    public void Laces_last_state_starts_ending_E_elsewhere() {
        Assert.Equal(new EndingRule.Ending("Cinematic_Ending_E", null, "Act3Ending", false),
            EndingRule.Elsewhere("lace_ending", "Transition To Ending"));
        Assert.True(EndingRule.ToEveryone("lace_ending", "Transition To Ending"));
        Assert.Null(EndingRule.Elsewhere("bellway_ride", "Transition To Ending"));
        Assert.Null(EndingRule.Elsewhere("lace_ending", "Crash"));
        Assert.Null(EndingRule.Elsewhere("lace_ending", "To End Cinematic A"));
    }

    // a game elsewhere plays it; one in her room follows it there; one already in the cinematic (its own ending came
    // first: run 2026-12-01_171221-pair4) or in no room does not play it again
    [Fact]
    public void Only_a_game_elsewhere_plays_it() {
        var c = EndingRule.Elsewhere("silk_ending", "To End Cinematic C")!;
        Assert.True(EndingRule.Plays("Cradle_02", "Cradle_03", c));
        Assert.False(EndingRule.Plays("Cradle_03", "Cradle_03", c));
        Assert.False(EndingRule.Plays("Cinematic_Ending_C", "Cradle_03", c));
        Assert.False(EndingRule.Plays(null, "Cradle_03", c));
    }

    // the choice and the states before her last cancel point stay in her room: the chooser can still let go
    [Theory]
    [InlineData("Bind Or Needolin")]
    [InlineData("Needolin Strum")]
    [InlineData("Bind 1")]
    [InlineData("Void Appear Antic")]
    [InlineData("Audio End")]
    public void Other_states_stay_in_her_room(string state) {
        Assert.Null(EndingRule.Elsewhere("silk_ending", state));
        Assert.False(EndingRule.ToEveryone("silk_ending", state));
    }
}
