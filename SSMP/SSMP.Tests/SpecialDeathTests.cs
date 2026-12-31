using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using Xunit;

public class SpecialDeathTests {
    [Theory]
    [InlineData(true, true, false, false)] // Wasp: marked dead, still playing its scripted animation.
    [InlineData(true, true, true, true)] // A boss can remove a summon past its special death.
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, false, false)] // Native death was prevented, for example after the hero died.
    [InlineData(false, true, true, false)]
    public void Copy_uses_the_native_removal_path(bool markedDead, bool scripted, bool overridden, bool regular) =>
        Assert.Equal(regular, SpecialDeath.UsesRegularPath(markedDead, scripted, overridden, true));

    [Theory]
    // A kind that does not follow its scripted death: its copy dies the regular way (NOTES 322)
    [InlineData(true, true, false, true)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, false)]
    public void Only_the_kinds_that_follow_it_take_the_scripted_path(bool markedDead, bool scripted, bool overridden,
        bool regular) =>
        Assert.Equal(regular, SpecialDeath.UsesRegularPath(markedDead, scripted, overridden, false));

    // (0.4 enemies, CRAWLSPACE) The Crypt Worm (Gromling): its scripted death flies, rolls and lands with its damaging
    // body still on in the scene host's game; its copy follows it, or the friend's screen ended the box at the kill
    [Fact]
    public void The_mists_wraith_comes_back_so_its_copy_lives_on() =>  // (0.7.3 network)
        Assert.False(SpecialDeath.UsesRegularPath(true, true, false, SpecialDeath.KindRespawns(EntityType.Wraith)));

    // (0.7.3 network) the Maestro calls a dead Tiny back, with its health (its Dead, Swoop In, Activate)
    [Fact]
    public void A_maestros_tiny_comes_back() => Assert.True(SpecialDeath.KindRespawns(EntityType.SongAutomatonTiny));

    [Fact]
    public void The_beaten_Pinstress_sits_up_again() {
        // her Set Defeated marks her dead, and Recover sits her up for her talk (NOTES 4126)
        Assert.True(SpecialDeath.KindRespawns(EntityType.Pinstress));
        Assert.False(SpecialDeath.UsesRegularPath(true, true, false, SpecialDeath.KindRespawns(EntityType.Pinstress)));
    }

    [Fact]
    public void The_crypt_worm_follows_its_scripted_death() => Assert.True(SpecialDeath.KindFollows(EntityType.Gromling));

    // (0.5 enemies B, PEAK E2) The Peaks Drifter's Die marks it dead, hides it and its own Respawn brings it back: its
    // copy keeps the special death, or it was removed for good at the first kill
    [Fact]
    public void A_drifters_copy_keeps_its_special_death_and_lives_on() {
        Assert.True(SpecialDeath.KindRespawns(EntityType.Driftlin));
        Assert.False(SpecialDeath.KindRespawns(EntityType.WoodWasp));
        Assert.False(SpecialDeath.UsesRegularPath(true, true, false, SpecialDeath.KindRespawns(EntityType.Driftlin)));
        Assert.True(SpecialDeath.UsesRegularPath(true, true, true, SpecialDeath.KindRespawns(EntityType.Driftlin)));
    }

    // (0.5 enemies A, 5c A) The Swamp Mosquito's Control brings it back after its Die: its copy keeps the special
    // death, or a hazard kill removed it for good while the scene host's flew again (Shadow_19)
    [Fact]
    public void A_swamp_mosquitos_copy_keeps_its_special_death_and_lives_on() {
        Assert.True(SpecialDeath.KindRespawns(EntityType.SwampSquit));
        Assert.False(SpecialDeath.UsesRegularPath(true, true, false, SpecialDeath.KindRespawns(EntityType.SwampSquit)));
    }

    // (0.7 Sounds A, known-differences row 68) Ward_02's Respawn Scene husks (Slasher: DregHusk, Slammer: Dregwheel):
    // their Control's Die marks them dead, Death Air, Death Land and Reset put them back in Dormant, and the scene sends
    // them out again; their copies keep the special death, or a kill removed each for good and the husks the scene sent
    // out again were not on the friend's screen (probe_husk_respawn)
    [Fact]
    public void A_ward_husks_copy_keeps_its_special_death_and_lives_on() {
        Assert.True(SpecialDeath.KindRespawns(EntityType.DregHusk));
        Assert.True(SpecialDeath.KindRespawns(EntityType.Dregwheel));
        Assert.False(SpecialDeath.UsesRegularPath(true, true, false, SpecialDeath.KindRespawns(EntityType.DregHusk)));
        Assert.True(SpecialDeath.UsesRegularPath(true, false, false, SpecialDeath.KindRespawns(EntityType.Dregwheel)));
    }

    [Fact]
    public void The_wasp_still_follows_and_others_do_not() {
        Assert.True(SpecialDeath.KindFollows(EntityType.WoodWasp));
        Assert.False(SpecialDeath.KindFollows(EntityType.Widow));
    }

    [Fact]
    public void The_bound_Widow_stays_until_her_end() {
        // (0.7.4) her clips draw the bind (widow_bind). NOTES 322 asked for the opposite, as her To Memory Scene ran in the
        // friend's game at the hand-over of her room; TakeoverStates.WentWithItsRunner keeps that off now (NOTES 4266)
        Assert.False(SpecialDeath.UsesRegularPath(true, true, false, SpecialDeath.KindRespawns(EntityType.Widow)));
        Assert.True(SpecialDeath.UsesRegularPath(true, true, true, SpecialDeath.KindRespawns(EntityType.Widow)));
        // a kind that follows holds each hide till it is dead (HideWaits), and she hides at each Tele Out of her fight
        Assert.False(SpecialDeath.KindFollows(EntityType.Widow));
    }
}
