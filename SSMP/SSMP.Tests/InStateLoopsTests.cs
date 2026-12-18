using SSMP.Game.Client.Entity.Action;
using Xunit;

namespace SSMP.Tests;

// 0.7 sounds B (the project's ruling, 2026-12-09): Coral_11's copy drill loop stopped about 0.25 s early in 97 of
// 137 cycles: the second state's play came before the first state's stop
public class InStateLoopsTests {
    [Fact]
    public void A_stop_after_a_later_play_took_the_source_leaves_it_playing() {
        object source = new(), impact = new(), drillIn = new();
        InStateLoops.Take(source, impact);
        InStateLoops.Take(source, drillIn);
        Assert.False(InStateLoops.Release(source, impact));
        Assert.True(InStateLoops.Release(source, drillIn));
    }

    [Fact]
    public void A_stop_in_the_games_order_stops_it() {
        object source = new(), impact = new(), drillIn = new();
        InStateLoops.Take(source, impact);
        Assert.True(InStateLoops.Release(source, impact));
        InStateLoops.Take(source, drillIn);
        Assert.True(InStateLoops.Release(source, drillIn));
    }

    [Fact]
    public void Sources_are_apart() {
        object a = new(), b = new(), one = new(), two = new();
        InStateLoops.Take(a, one);
        InStateLoops.Take(b, two);
        Assert.True(InStateLoops.Release(a, one));
        Assert.True(InStateLoops.Release(b, two));
    }
}
