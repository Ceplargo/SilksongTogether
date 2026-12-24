using System.Linq;
using SSMP.Game.Client;
using Xunit;

// The Cogwork Dancers' whole fight (2026-12-20_034543-pair3): 96 piece bounces in one game, 108 in the other, 19 of them
// within 0.15 s of one there
public class HitPiecesTests {
    [Fact]
    public void One_hit_throws_the_same_in_both_games() => Assert.Equal(HitPieces.Seed("Dancer A", 455), HitPieces.Seed("Dancer A(Clone)", 455));

    [Fact]
    public void Another_hit_or_dancer_throws_otherwise() {
        var seeds = Enumerable.Range(1, 400).SelectMany(h => new[] { HitPieces.Seed("Dancer A", h), HitPieces.Seed("Dancer B", h) });
        Assert.Equal(800, seeds.Distinct().Count());
    }

    [Theory]
    [InlineData("Cog_Dancers", "Dancer B(Clone)", true)]
    [InlineData("Cog_Dancers", "Death Chunks 2", true)]
    [InlineData("Cog_Dancers", "Hornet", false)]
    [InlineData("Clover_10", "Dancer B", false)] // the Clover Dancers: not proven there
    public void Only_the_Cogwork_Dancers(string room, string thrower, bool seeded) =>
        Assert.Equal(seeded, HitPieces.Throws(room, thrower));

    // a chunk jumped at each slam in the room's game and lay still in the other (2026-12-20_064946-pair4, five clinks)
    [Theory]
    [InlineData("Cog_Dancers", "ARENA IMPACT", true)]
    [InlineData("Cog_Dancers", "BLADE SPHERE", false)]
    [InlineData("Cog_Dancers", null, false)]
    [InlineData("Clover_10", "ARENA IMPACT", false)]
    public void A_slam_goes_on_to_the_other_games(string room, string? word, bool passes) =>
        Assert.Equal(passes, HitPieces.PassesSlam(room, word));

    [Fact]
    public void A_pieces_bounces_go_by_its_throw_and_its_own_count() {
        object here = new(), there = new(), other = new();
        HitPieces.Thrown(here, 7, 0);
        HitPieces.Thrown(there, 7, 0);
        HitPieces.Thrown(other, 7, 1);
        var first = HitPieces.Bounce(here);
        Assert.NotNull(first);
        Assert.Equal(first, HitPieces.Bounce(there));
        Assert.NotEqual(first, HitPieces.Bounce(here));
        Assert.NotEqual(first, HitPieces.Bounce(other));
    }

    [Fact]
    public void A_piece_thrown_again_starts_anew_and_another_objects_bounce_is_its_own() {
        object piece = new(), again = new();
        HitPieces.Thrown(piece, 7, 0);
        var first = HitPieces.Bounce(piece);
        HitPieces.Thrown(piece, 7, 0);
        Assert.Equal(first, HitPieces.Bounce(piece));
        Assert.Null(HitPieces.Bounce(again));
    }
}
