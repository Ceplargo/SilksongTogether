using BossRule;
using Xunit;

namespace BossRule.Tests;

// (0.7.1 World, S34) known differences, NOTES 2900: after Lace's tower win only the player who talked to her corpse saw
// her Silk Heart come out; the other game had none to follow into its memory.
public class LaceHeartRuleTests {
    // the two hearts that come out in one game alone; the Bell Beast's comes out in both by itself
    [Theory]
    [InlineData("Song_Tower_01", "defeatedLaceTower")]
    [InlineData("Ward_02", "wardBossDefeated")]
    [InlineData("Bone_05", null)]
    [InlineData(null, null)]
    public void Each_rooms_heart_has_its_own_win(string? room, string? win) => Assert.Equal(win, LaceHeartRule.Win(room));

    // NOTES 2815: he loads again once the player in the memory is lost, and stood there for good as that player came back
    [Theory]
    [InlineData("Idle", false, true)]
    [InlineData("Idle", true, false)]  // won here, his heart out: his room is left as it is
    [InlineData("Arena Start", false, false)]
    [InlineData("Boss Phase 2", false, false)]
    [InlineData(null, false, false)]
    public void The_ward_boss_goes_only_before_his_fight(string? arena, bool heartOut, bool goes) =>
        Assert.Equal(goes, LaceHeartRule.BossGoes(arena, heartOut));

    [Fact]
    public void Her_corpse_waiting_here_dies_and_the_heart_comes_out() =>
        Assert.Equal(LaceStep.Dies, LaceHeartRule.Step(false, false, "Idle"));

    // the word can come before her corpse does (a packet ahead of the entity's, or a player who came in late)
    [Fact]
    public void No_corpse_here_still_brings_the_heart_out() =>
        Assert.Equal(LaceStep.Heart, LaceHeartRule.Step(false, false, null));

    [Theory]
    [InlineData("Talk 1 Start")]
    [InlineData("Talk 1 Continue")]
    [InlineData("Drop Pause")]
    [InlineData("Drop Down")]
    [InlineData("Is Hurt")]
    [InlineData("Talk 2 Start")]
    public void This_player_still_talking_has_the_talk_ended(string talk) =>
        Assert.Equal(LaceStep.EndTalk, LaceHeartRule.Step(false, false, talk));

    [Theory]
    [InlineData("End Pause")]
    [InlineData("Death")]
    [InlineData("Death 2")]
    [InlineData("End")]
    public void A_talk_already_ending_brings_its_own_heart_out(string talk) =>
        Assert.Equal(LaceStep.None, LaceHeartRule.Step(false, false, talk));

    [Theory]
    [InlineData("Idle")]
    [InlineData("Talk 1 Start")]
    [InlineData(null)]
    public void A_heart_out_or_had_never_comes_twice(string? talk) {
        Assert.Equal(LaceStep.None, LaceHeartRule.Step(true, false, talk));
        Assert.Equal(LaceStep.None, LaceHeartRule.Step(false, true, talk));
    }
}
