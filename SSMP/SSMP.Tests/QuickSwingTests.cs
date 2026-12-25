using SSMP.Animation;
using SSMP.Animation.Effects;
using Xunit;

namespace SSMP.Tests;

/// <summary>(coop, 0.7.2) A swing under Flea Brew, as fast on its copy as on the player's own screen.</summary>
public class QuickSwingTests {
    [Theory]
    [InlineData(true, true, 1.5f)]
    [InlineData(true, false, 1f)] // one the game leaves alone: the Beast's spin
    [InlineData(false, true, 1f)]
    public void A_slash_under_Flea_Brew_plays_at_its_crests_speed(bool quick, bool affected, float speed) =>
        Assert.Equal(speed, QuickSwing.Of(quick, affected, 1.5f));

    [Theory]
    [InlineData("Slash", false, true)]
    [InlineData("SlashAlt", false, true)]
    [InlineData("UpSlash", false, true)]
    [InlineData("WallSlash", false, true)]
    [InlineData("DownSlash", true, true)]
    [InlineData("DownSlashAlt", true, true)]
    [InlineData("DownSlash", false, false)] // the Shaman's
    [InlineData("DashAttackSlash", true, false)]
    [InlineData("Downstab", true, false)]
    public void The_players_clip_is_faster_where_the_game_plays_it_faster(string clip, bool plainDownSlash, bool faster) =>
        Assert.Equal(faster, QuickSwing.SpeedsBody(System.Enum.Parse<AnimationClip>(clip), plainDownSlash));
}
