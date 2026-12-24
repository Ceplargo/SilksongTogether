using SSMP.Game.Client;
using Xunit;

// The Cogwork Dancers' whole fight (2026-12-20_034543-pair3): hero_parry 4 and 4, none of them in both games
public class NeedleParryTests {
    [Fact]
    public void A_parrys_places_come_back_whole() {
        var back = NeedleParry.Read(NeedleParry.Info(-12.25f, 340.5f, 7.5f, -8f, true));
        Assert.Equal((-12.25f, 340.5f, 7.5f, -8f, true), back);
        Assert.False(NeedleParry.Read(NeedleParry.Info(1f, 2f, 3f, 4f, false))!.Value.small);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 })]
    public void A_wrong_info_is_no_parry(byte[]? info) => Assert.Null(NeedleParry.Read(info));

    // DamageHero.NailClash: where its flash comes, from the needle, by the swing's direction
    [Theory]
    [InlineData(0f, 1f, 1.5f, 0f)]
    [InlineData(90f, 1f, 0f, 1.5f)]
    [InlineData(180f, 1f, -1.5f, 0f)]
    [InlineData(270f, 1f, -1.5f, -1f)]
    [InlineData(270f, -1f, 1.5f, -1f)]
    public void The_flash_comes_where_the_games_does(float direction, float facing, float x, float y) =>
        Assert.Equal((x, y), NeedleParry.Flash(direction, facing, true));

    [Fact]
    public void A_tools_flash_comes_at_the_tool() => Assert.Equal((0f, 0f), NeedleParry.Flash(0f, 1f, false));
}
