using System.Linq;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

public class TurnRepeatsTests {
    private static TurnRepeats<string> Made() => new((a, b) => a == b);

    private static string[] Sends(TurnRepeats<string> repeats, int sends) =>
        Enumerable.Range(0, sends).Select(_ => string.Join(",", repeats.Due().Select(d => $"{d.Id}:{d.Value}"))).ToArray();

    [Fact]
    public void A_turn_goes_in_three_sends_in_a_row() {
        var repeats = Made();
        repeats.Note(7, "left");
        Assert.Equal(new[] { "7:left", "7:left", "7:left", "" }, Sends(repeats, 4));
        repeats.Note(7, "right");
        Assert.Equal(new[] { "7:right", "7:right", "7:right", "" }, Sends(repeats, 4));
    }

    [Fact]
    public void An_unturned_facing_goes_once_as_before() {
        var repeats = Made();
        repeats.Note(7, "left");
        Sends(repeats, 3);
        repeats.Note(7, "left");
        Assert.Equal(new[] { "7:left", "" }, Sends(repeats, 2));
    }

    [Fact]
    public void A_relayed_repeat_does_not_start_the_count_again() {
        var repeats = Made();
        repeats.Note(7, "left");
        Sends(repeats, 1);
        repeats.Note(7, "left");  // the scene host's own repeat, on the server
        Assert.Equal(new[] { "7:left", "7:left", "" }, Sends(repeats, 3));
    }

    [Fact]
    public void A_newer_turn_replaces_one_still_repeating() {
        var repeats = Made();
        repeats.Note(7, "left");
        Sends(repeats, 1);
        repeats.Note(7, "right");
        Assert.Equal(new[] { "7:right", "7:right", "7:right", "" }, Sends(repeats, 4));
    }

    [Fact]
    public void A_turn_sent_twice_in_one_frame_goes_in_three_sends() {
        var repeats = Made();
        repeats.Note(7, "left");
        repeats.Note(7, "left");  // Entity's frame-end send (a Cogwork Dancer's clip), with the boxes again
        Assert.Equal(new[] { "7:left", "7:left", "7:left", "" }, Sends(repeats, 4));
    }

    [Fact]
    public void A_cleared_room_forgets_its_facings() {
        var repeats = Made();
        repeats.Note(7, "left");
        Sends(repeats, 3);
        repeats.Clear();
        repeats.Note(7, "left");  // another room's body of that id
        Assert.Equal(new[] { "7:left", "7:left", "7:left" }, Sends(repeats, 3));
    }
}
