using SSMP.Game.Client.Entity.Action;
using Xunit;

// (0.7.3) the register events of the Huge Gull and the kelp hulk their rooms listen for, by the rooms' dumps
public class BossWordsTests {
    [Theory]
    [InlineData("RUCKUS STOP")]
    [InlineData("TAVERN GULL ROAR")]
    [InlineData("GULL LEFT")]  // opens the tavern's door
    [InlineData("GULL SMASH START")]
    [InlineData("DREADCLAW WAKE")]
    [InlineData("GARMOND ROAR")]  // Zaza hides on it, and mourns him only from there
    public void The_rooms_words_go_to_every_game(string word) => Assert.True(BossWords.Sends(word));

    [Theory]
    [InlineData("JELLY EGG SUMMON")]  // the scene host's summoner answers it: the eggs come as its spawns
    [InlineData("BOSS ROAR")]
    [InlineData("SUMMON")]
    [InlineData(null)]
    public void Other_words_do_not(string? word) => Assert.False(BossWords.Sends(word));

    // Stab and Stomp send GULL SMASH END as they end, by an action no copy runs: the platforms then broke at any touch
    [Theory]
    [InlineData("GULL SMASH START", "GULL SMASH END")]
    [InlineData("GULL LEFT", null)]
    public void A_smash_is_over_when_its_state_ends(string word, string? end) => Assert.Equal(end, BossWords.EndOf(word));
}
