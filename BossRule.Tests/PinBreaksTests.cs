using Xunit;

namespace BossRule.Tests;

public class PinBreaksTests {
    private const string Pin6 = "Whole Scene/Ground Pin (6)";
    private const string Pin2 = "Whole Scene/Ground Pin (2)";

    [Fact]
    public void A_visit_looks_for_its_pins_at_most_max_looks_times() {
        var breaks = new PinBreaks();
        for (var i = 0; i < PinBreaks.MaxLooks; i++) Assert.True(breaks.Looks());
        Assert.False(breaks.Looks());
    }

    [Fact]
    public void A_new_room_looks_again() {
        var breaks = new PinBreaks();
        for (var i = 0; i <= PinBreaks.MaxLooks; i++) breaks.Looks();
        breaks.Clear();
        Assert.True(breaks.Looks());
    }

    [Fact]
    public void A_pin_the_scene_hosts_game_breaks_is_told_once() {
        var breaks = new PinBreaks();
        Assert.False(breaks.Sends(Pin6, false, false));
        Assert.True(breaks.Sends(Pin6, true, false));
        Assert.False(breaks.Sends(Pin6, true, false));
    }

    [Fact]
    public void A_pin_first_seen_broken_is_not_told() {
        // a game that came into the room after the pin broke did not see it break
        var breaks = new PinBreaks();
        Assert.False(breaks.Sends(Pin6, true, false));
    }

    [Fact]
    public void A_following_game_tells_none_of_its_breaks() {
        var breaks = new PinBreaks();
        breaks.Sends(Pin6, false, true);
        Assert.False(breaks.Sends(Pin6, true, true));
    }

    [Fact]
    public void A_following_game_breaks_only_the_told_pin_while_it_is_whole() {
        var breaks = new PinBreaks();
        breaks.Told(Pin6);
        Assert.True(breaks.Due(Pin6, false, true));
        Assert.False(breaks.Due(Pin6, true, true)); // broken already: its own spikes, or the break applied
        Assert.False(breaks.Due(Pin2, false, true)); // never told
    }

    [Fact]
    public void A_game_that_does_not_follow_breaks_nothing_it_is_told() {
        var breaks = new PinBreaks();
        breaks.Told(Pin6);
        Assert.False(breaks.Due(Pin6, false, false));
    }

    [Fact]
    public void A_new_room_forgets_what_was_seen_and_told() {
        var breaks = new PinBreaks();
        breaks.Sends(Pin6, false, false);
        breaks.Told(Pin2);
        breaks.Clear();
        Assert.False(breaks.Sends(Pin6, true, false)); // first seen broken in the new room
        Assert.False(breaks.Due(Pin2, false, true));
    }
}
