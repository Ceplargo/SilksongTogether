using SSMP.Game.Client.Entity.Action;
using Xunit;

public class SingThreadsTests {
    // (0.7 looks, C10 2b) a copy's sing shows the threads, as the game's OnEnter
    [Fact]
    public void A_sing_shows_its_threads() => Assert.True(SingThreads.Shows(false, false));

    // none when the action has no thread effects, or a forced sing holds the singer
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void None_without_them(bool noThreadEffects, bool inForcedSing) =>
        Assert.False(SingThreads.Shows(noThreadEffects, inForcedSing));

    // the puppet-string threads unless the action has none or the world is the Black Thread one
    [Fact]
    public void Puppet_strings_by_default() => Assert.True(SingThreads.Puppet(false, false));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void No_puppet(bool noPuppetString, bool blackThreadWorld) =>
        Assert.False(SingThreads.Puppet(noPuppetString, blackThreadWorld));
}
