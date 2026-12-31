using Xunit;

namespace BossRule.Tests;

// (0.7.4) an achievement for a thing the group shares goes to every player in the game
public class AchievementsTests {
    [Theory]
    [InlineData("FIRST_WISH")]
    [InlineData("BELLWAYS_FULL")]
    [InlineData("TUBES_FULL")]
    [InlineData("CITADEL_SONG")]
    [InlineData("FLEAS_ALL")]
    [InlineData("DEFEATED_WIDOW")]
    [InlineData("PINSTRESS_WISH")]
    [InlineData("JOURNAL_FULL")]     // Nuu gives it once in a save, items shared or not
    public void What_the_save_shares_goes_to_everyone_with_items_shared_or_not(string key) {
        Assert.True(Achievements.ForEveryone(key, itemSharing: true));
        Assert.True(Achievements.ForEveryone(key, itemSharing: false));
    }

    [Theory]
    [InlineData("ALL_MASKS")]
    [InlineData("ALL_SILK_HEARTS")]
    [InlineData("ALL_MAPS")]
    [InlineData("BAY_DEFEAT_BLUEBLOOD")]
    public void An_items_goes_to_everyone_only_while_items_are_shared(string key) {
        Assert.True(Achievements.ForEveryone(key, itemSharing: true));
        Assert.False(Achievements.ForEveryone(key, itemSharing: false));
    }

    [Theory]
    [InlineData("SPEEDRUN_1")]       // this player's own play time and mode, read in their own ending
    [InlineData("STEEL_SOUL")]
    [InlineData("COMPLETION")]
    [InlineData("ENDING_A")]         // EndingRule gives it to everyone already
    [InlineData("FIRST_TOOL")]       // an arriving tool or crest is unlocked by the game's own call, which awards it here
    [InlineData("ALL_CRESTS")]
    [InlineData("BELLHOME")]         // the game gives it to each player who walks into the finished house
    [InlineData("A_LATER_VERSIONS")] // Steam can't take one back: a key the lists don't know stays with its player
    public void The_rest_stays_with_its_player(string key) => Assert.False(Achievements.ForEveryone(key, itemSharing: true));

    [Fact]
    public void Its_note_round_trips_exactly() {
        var note = new EarnedNote("FIRST_WISH");
        Assert.Equal(note, DialogueShare.Decode(DialogueShare.Encode(note)));
    }
}
