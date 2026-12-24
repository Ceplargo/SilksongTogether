using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class SetupHealthTests {
    // (0.6) Bone_18's threaded Pilgrim: its entity took 20, then its threaded setup made it 80 (customHPMultiplier 4)
    [Fact]
    public void A_threaded_setups_rise_is_the_start_health() => Assert.Equal(80, SetupHealth.Start(20, 20, 80, true));

    // a setup that left its health alone (an enemy that rolled not threaded) keeps the last health, a hit's included
    [Fact]
    public void A_setup_that_changed_nothing_keeps_the_last_health() => Assert.Equal(14, SetupHealth.Start(14, 30, 30, true));

    // (0.7 sounds A) Bone_18's hidden original set up before its copy, whose own health is still 20: no drop of the copy
    [Fact]
    public void A_hidden_originals_setup_leaves_the_copys_last_health() =>
        Assert.Equal(20, SetupHealth.Start(20, 20, 80, false));

    // (6c A) Shellwood_01's Pilgrim Fisher Enemy BT: the copy, made again on re-entry, took the scene host's 95, then its
    // own setup ran and made it 332; the host's health already came after the host's setup, so the copy keeps it
    [Fact]
    public void A_copy_holding_the_hosts_health_keeps_it() => Assert.True(SetupHealth.KeepsHost(true));

    // a copy with no health from the scene host yet makes the same setup as the host's game (Bone_18: 20 to 80)
    [Fact]
    public void An_enemy_with_no_health_from_another_game_takes_its_setup() => Assert.False(SetupHealth.KeepsHost(false));
}
