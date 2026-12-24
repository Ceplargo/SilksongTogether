using SSMP.Game.Client.Entity;
using Xunit;

public class HiddenFsmsTests {
    // (0.7 looks) a hidden original's FSMs stay off, whether or not this game learned the room's runner (the second game
    // in never does)
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Held(bool uninterruptedStartup, bool sceneHostDetermined) =>
        Assert.True(HiddenFsms.Holds(uninterruptedStartup, sceneHostDetermined));

    // but an uninterrupted native startup runs them until the role is known
    [Fact]
    public void Not_in_a_native_startup_before_the_role() => Assert.False(HiddenFsms.Holds(true, false));

    // (the Fourth Chorus) holding her FSMs reads their music cues, so the friend's game can apply the host's SongGolem cue
    [Fact]
    public void Holding_reads_the_music() => Assert.True(HiddenFsms.ReadsMusic(true));

    [Fact]
    public void Not_holding_reads_none() => Assert.False(HiddenFsms.ReadsMusic(false));

    // her copy's Head (SG_head, an entity of its own, so not in the copy) is found under her original
    [Fact]
    public void A_copy_finds_a_taken_child_under_its_original() => Assert.True(HiddenFsms.LooksInOriginal(false, true));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Not_when_found_or_not_a_copy(bool foundOnCopy, bool isCopy) =>
        Assert.False(HiddenFsms.LooksInOriginal(foundOnCopy, isCopy));

    // SG_head has a copy of its own (an entity): the copy's FindChild takes it
    [Fact]
    public void A_taken_child_with_a_copy_is_taken() => Assert.True(HiddenFsms.TakesChild(false, true, true));

    // the census (2026-12-07_203746-sweep-pair3): the Bone Hunters' copies took their hidden originals' own Unalert Range,
    // which has no copy: another enemy's object, which FindAlertRange's replay refuses to keep
    [Fact]
    public void An_originals_own_child_with_no_copy_is_not_taken() => Assert.False(HiddenFsms.TakesChild(false, true, false));
}
