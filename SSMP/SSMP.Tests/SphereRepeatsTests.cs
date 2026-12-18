using System.Linq;
using SSMP.Game.Client;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7 looks, C10) The Phantom's Stabbing at lag 50 (2026-12-08_144705-sweep): 5 spheres in the host's game, 4
/// in the friend's, one datagram toward the friend dropped. Each sphere is numbered and goes in three sends.</summary>
public class SphereRepeatsTests {
    [Fact]
    public void A_sphere_whose_first_send_is_lost_still_shows_once() {
        var repeats = new SphereRepeats();
        var seen = new CatchSpheres.Seen();
        repeats.Note(CatchSpheres.Info(1, 41));
        var sends = Enumerable.Range(0, 4).Select(_ => repeats.Due()).ToList();
        // the first send is the one lost; the next ones still carry it
        var shown = sends.Skip(1).SelectMany(s => s).Count(info => seen.First(7, CatchSpheres.Number(info), 1.0));
        Assert.Equal(1, shown);
        Assert.Empty(sends[3]);
    }

    [Fact]
    public void A_repeat_never_shows_a_sphere_twice() {
        var seen = new CatchSpheres.Seen();
        var info = CatchSpheres.Info(1, 41);
        Assert.Equal(1, Enumerable.Range(0, 3).Count(i => seen.First(7, CatchSpheres.Number(info), 1.0 + 0.017 * i)));
    }

    [Fact]
    public void Two_spheres_of_one_frame_both_go_in_each_of_three_sends() {
        var repeats = new SphereRepeats();
        byte[] a = CatchSpheres.Info(1, 41), b = CatchSpheres.Info(1, 42);
        repeats.Note(a);
        repeats.Note(b);
        for (var i = 0; i < SphereRepeats.Sends; i++) Assert.Equal([a, b], repeats.Due());
        Assert.Empty(repeats.Due());
    }

    [Fact]
    public void Another_player_s_sphere_of_the_same_number_shows() {
        var seen = new CatchSpheres.Seen();
        Assert.True(seen.First(7, 41, 1.0));
        Assert.True(seen.First(8, 41, 1.0));
        Assert.False(seen.First(8, 41, 1.017));
    }

    [Fact]
    public void A_number_seen_long_ago_shows_again() {
        // a game that joins again numbers from 1 again
        var seen = new CatchSpheres.Seen();
        Assert.True(seen.First(7, 1, 1.0));
        Assert.False(seen.First(7, 1, 1.1));
        Assert.True(seen.First(7, 1, 1.0 + CatchSpheres.Seen.KeepS + 1.0));
    }

    [Fact]
    public void A_sphere_s_kind_and_number_go_through_its_effect_info() {
        var info = CatchSpheres.Info(2, 0x1234);
        Assert.Equal(2, CatchSpheres.Read(info));
        Assert.Equal((ushort) 0x1234, CatchSpheres.Number(info));
    }
}
