using BossRule;
using Xunit;

namespace BossRule.Tests;

public class MusicWordsTests {
    private const float Late = MusicWords.WaitS + 0.1f;

    [Fact]
    public void A_cue_is_said_once_and_again_to_a_new_ghost() {
        var words = new MusicWords();
        Assert.Equal("Bone", words.Say("Bone", 1));
        Assert.Null(words.Say("Bone", 1));
        Assert.Equal("", words.Say("", 1));
        Assert.Equal("", words.Say("", 2));
    }

    [Fact]
    public void A_ghost_takes_its_friends_cue_once_it_has_differed_for_a_moment() {
        var words = new MusicWords();
        Assert.Null(words.Take(1, "", "Memory", 0f));  // nothing told
        words.Told(1, "Cradle", 1);
        words.Told(2, "Other", 1);
        Assert.Null(words.Take(1, "", "Memory", 10f));
        Assert.Null(words.Take(1, "", "Memory", 10.5f));
        Assert.Equal("Cradle", words.Take(1, "", "Memory", 10f + Late));
    }

    [Fact]
    public void Its_own_zone_in_time_leaves_nothing_to_take() {
        var words = new MusicWords();
        words.Told(1, "Bone", 1);
        Assert.Null(words.Take(1, "", "Bone_01", 0f));
        Assert.Null(words.Take(1, "Bone", "Bone_01", 0.5f));
        Assert.Null(words.Take(1, "", "Bone_01", Late));  // apart anew
    }

    [Fact]
    public void A_cue_is_taken_once_a_room() {
        var words = new MusicWords();
        words.Told(1, "", 1);
        words.Take(1, "Greymoor", "Bellway_02", 0f);
        Assert.Equal("", words.Take(1, "Greymoor", "Bellway_02", Late));
        words.Take(1, "Greymoor", "Bellway_02", 10f);
        Assert.Null(words.Take(1, "Greymoor", "Bellway_02", 10f + Late));
        words.NewRoom();
        words.Take(1, "Greymoor", "Bellway_02", 20f);
        Assert.Equal("", words.Take(1, "Greymoor", "Bellway_02", 20f + Late));
    }

    [Fact]
    public void The_dark_opened_and_the_masks_gone_are_said_too() {
        var words = new MusicWords();
        words.Say("Cradle", 1);
        Assert.Equal("Cradle", words.Say("Cradle", 1, wide: true));
        Assert.Equal("Cradle", words.Say("Cradle", 1, wide: true, masks: false));
        Assert.Null(words.Say("Cradle", 1, wide: true, masks: false));
    }

    [Fact]
    public void A_ghost_opens_the_dark_its_friend_has_open_and_never_closes_it() {
        var words = new MusicWords();
        Assert.False(words.Opens(1, false, 0f));  // nothing told
        words.Told(1, "Cradle", 1, wide: true);
        Assert.False(words.Opens(1, false, 1f));
        Assert.True(words.Opens(1, false, 1f + Late));
        Assert.False(words.Opens(1, true, 10f));
        words.Told(1, "Cradle", 2);
        Assert.False(words.Opens(1, true, 20f));
        Assert.False(words.Opens(1, true, 20f + Late));
    }

    [Fact]
    public void A_ghosts_masks_go_and_come_with_its_friends() {
        var words = new MusicWords();
        Assert.False(words.TurnsMasks(1, true, 0f));  // nothing told
        words.Told(1, "", 1, masks: false);
        Assert.False(words.TurnsMasks(1, true, 1f));
        Assert.True(words.TurnsMasks(1, true, 1f + Late));
        Assert.False(words.TurnsMasks(1, false, 5f));
        words.Told(1, "", 2);
        Assert.False(words.TurnsMasks(1, false, 6f));
        Assert.True(words.TurnsMasks(1, false, 6f + Late));
    }

    [Fact]
    public void Masks_apart_for_less_than_a_moment_stay() {
        var words = new MusicWords();
        words.Told(1, "", 1, masks: false);
        Assert.False(words.TurnsMasks(1, true, 0f));
        words.Told(1, "", 2);
        Assert.False(words.TurnsMasks(1, true, 0.5f));
        words.Told(1, "", 3, masks: false);
        Assert.False(words.TurnsMasks(1, true, Late));  // apart anew
    }

    [Theory]
    [InlineData(5, 4, "new")]
    [InlineData(5, 5, "new")]
    [InlineData(5, 6, "late")]
    [InlineData(65535, 0, "late")]  // the count goes round
    [InlineData(0, 65535, "new")]
    public void A_word_that_comes_late_changes_nothing(int first, int second, string plays) {
        var words = new MusicWords();
        words.Told(1, "new", (ushort) first);
        words.Told(1, "late", (ushort) second);
        words.Take(1, "", "Room", 0f);
        Assert.Equal(plays, words.Take(1, "", "Room", Late));
    }
}
