using SSMP.Game.Client.Entity;
using Xunit;

// 0.7.4 Players: after any return to Cog_10 nobody could give the broken Second Sentinel the heart
public class SleepingKnightTests {
    [Theory]
    [InlineData("Song Knight Sleeping", true)]
    [InlineData("Song Knight", false)] // the fight stays shared
    [InlineData("Song Knight BattleEncounter", false)]
    [InlineData("Song Knight Resting NPC", false)] // BossRule's CopyTalk has him
    public void Only_the_broken_one_is_left_out(string name, bool her) =>
        Assert.Equal(her, SleepingKnight.IsHer(name));
}
