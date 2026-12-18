using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class CorpseAnimatorsTests {
    // a Tar Slug's exploding corpse, as its death effects name it in either game
    [Fact]
    public void A_tar_slugs_exploding_corpse_always_animates() {
        Assert.True(CorpseAnimators.Runs("Corpse Tar Slug Expl(Clone)"));
        Assert.True(CorpseAnimators.Runs("Corpse Tar Slug Expl"));
    }

    // another corpse keeps its own culling, as in the game alone
    [Fact]
    public void Another_corpse_keeps_its_own_culling() {
        Assert.False(CorpseAnimators.Runs("Corpse Dock Bomber(Clone)"));
        Assert.False(CorpseAnimators.Runs("Corpse Rock Roller(Clone)"));
    }
}
