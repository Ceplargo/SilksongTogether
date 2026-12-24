using SSMP.Game.Client;
using Xunit;

namespace SSMP.Tests;

public class HeldHeroTests {
    [Fact]
    public void The_attack_s_name_goes_through_its_effect_info() =>
        Assert.Equal("Cross Slash", HeldHero.Read(HeldHero.Info("Cross Slash")));

    // the twins' cases: nothing is held without a name
    [Fact]
    public void No_effect_info_holds_no_attack() => Assert.Null(HeldHero.Read(null));

    [Fact]
    public void An_empty_effect_info_holds_no_attack() => Assert.Null(HeldHero.Read([]));

    [Fact]
    public void A_name_too_long_to_send_is_not_sent() => Assert.Empty(HeldHero.Info(new string('x', 65)));

    // (0.7 looks, NOTES 2206) each catch sent once more AgainS after its first send, and only once
    [Fact]
    public void A_catch_is_due_once_more_after_AgainS() {
        var repeats = new HeldHero.Repeats();
        repeats.Sent("Cross Slash", 10f);
        Assert.Empty(repeats.Due(10f + HeldHero.AgainS / 2));
        Assert.Equal(["Cross Slash"], repeats.Due(10f + HeldHero.AgainS));
        Assert.Empty(repeats.Due(11f));
    }

    [Fact]
    public void Two_catches_are_each_due_in_turn() {
        var repeats = new HeldHero.Repeats();
        repeats.Sent("Cross Slash", 10f);
        repeats.Sent("Cross Slash", 10.05f);
        Assert.Equal(["Cross Slash"], repeats.Due(10.1f));
        Assert.Equal(["Cross Slash"], repeats.Due(10.2f));
        Assert.Empty(repeats.Due(10.3f));
    }

    [Fact]
    public void A_second_send_rides_another_datagram_and_lands_inside_the_slash() =>
        Assert.InRange(HeldHero.AgainS, 0.05f, 0.3f);  // past a 50 ms tick, well inside the ~0.75 s hold
}
