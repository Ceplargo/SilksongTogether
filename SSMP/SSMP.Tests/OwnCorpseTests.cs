using SSMP.Game.Client.Entity;
using Xunit;

namespace SSMP.Tests;

public class OwnCorpseTests {
    [Fact]
    public void TheNormalStatesCorpseIsTakenAndNothingElse() {
        Assert.True(OwnCorpse.Takes("Normal", "CorpsePrefab"));
        // the same state's other set (its animations), and the silver kind's corpse, which the game has switched off
        Assert.False(OwnCorpse.Takes("Normal", "Library"));
        Assert.False(OwnCorpse.Takes("Silver", "CorpsePrefab"));
        Assert.False(OwnCorpse.Takes("Normal", null));
    }
}
