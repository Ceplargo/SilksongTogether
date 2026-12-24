using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class StageStartsTests {
    [Theory]
    [InlineData("Burst F", "Bursts", true)] // Trobbio's trapdoors: one animation, no FSM
    [InlineData("Burst F", "Dive Patterns", false)]
    [InlineData("Burst F", null, false)]
    [InlineData("Flare Glitter 1", "Bursts", false)]
    public void Only_a_trapdoor_bursts_parts_are_its_own_animations(string name, string? parent, bool own) =>
        Assert.Equal(own, StageStarts.OwnParts(name, parent));

    private const float Grace = 0.3f;

    [Fact]
    public void One_its_copied_fsm_put_out_stays_on_while_the_hosts_word_catches_up() {
        var startedAt = StageStarts.None;
        // the Phantom's copied G Throw switched her pin on here; the host's word, a delay old, still has it in
        Assert.True(StageStarts.LeavesOn(hostOut: false, wasOn: false, isOn: true, ref startedAt, 10f, Grace));
        Assert.Equal(10f, startedAt);
        Assert.True(StageStarts.LeavesOn(hostOut: false, wasOn: true, isOn: true, ref startedAt, 10.1f, Grace));
        // the host's word that it is out comes: nothing is waited on any more
        Assert.False(StageStarts.LeavesOn(hostOut: true, wasOn: true, isOn: true, ref startedAt, 10.15f, Grace));
        Assert.True(float.IsNaN(startedAt));
    }

    [Fact]
    public void One_the_host_still_has_in_after_the_grace_goes_off() {
        var startedAt = StageStarts.None;
        Assert.True(StageStarts.LeavesOn(hostOut: false, wasOn: false, isOn: true, ref startedAt, 10f, Grace));
        Assert.False(StageStarts.LeavesOn(hostOut: false, wasOn: true, isOn: true, ref startedAt, 10.31f, Grace));
    }

    [Fact]
    public void One_on_before_that_the_host_puts_in_is_switched_off() {
        // on here and the host's word turns to in: it was on already, so nothing started here
        var startedAt = StageStarts.None;
        Assert.False(StageStarts.LeavesOn(hostOut: false, wasOn: true, isOn: true, ref startedAt, 10f, Grace));
        Assert.True(float.IsNaN(startedAt));
    }

    [Fact]
    public void One_left_on_deals_no_damage_till_the_hosts_word_comes() {
        // before StageStarts the follow had it off in those frames, so it had no box
        Assert.Equal(0, StageStarts.Dealt(leftOn: true, own: 2));
        Assert.Equal(2, StageStarts.Dealt(leftOn: false, own: 2));
    }

    [Fact]
    public void One_put_out_again_during_its_catch_is_no_start() {
        // the Last Judge's censer (2026-12-17_130942-pair4): her Pull Back's switch-on landed 0.07 s into her Catch
        Assert.True(StageStarts.CatchEnds(atCatch: true));
        Assert.False(StageStarts.CatchEnds(atCatch: false));
    }

    [Fact]
    public void A_damager_reports_switch_on_waits_for_the_word_that_brings_its_place() {
        // 2026-12-17_103432-pair4: the slam on at 791.767 s, the host's first update of it here at 791.817 s
        Assert.True(StageStarts.BoxWaits(told: true, hostOut: false));
        Assert.False(StageStarts.BoxWaits(told: true, hostOut: true));
        Assert.False(StageStarts.BoxWaits(told: false, hostOut: false)); // no word of it yet in this room: as before
    }

    [Fact]
    public void One_off_here_waits_on_nothing() {
        var startedAt = 9.9f;
        Assert.False(StageStarts.LeavesOn(hostOut: false, wasOn: true, isOn: false, ref startedAt, 10f, Grace));
        Assert.True(float.IsNaN(startedAt));
    }
}
