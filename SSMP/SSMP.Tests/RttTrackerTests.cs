using System.Collections.Generic;
using System.Linq;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

/// <summary>(0.7.3) The ping of a slow link by Direct IP: at 300 ms every update counted as lost (NOTES 3561).</summary>
public class RttTrackerTests {
    private const int Every = 17;
    private long _now;

    // one side's first seconds on a link with this ping, as UpdateManager runs it: each update that comes answers the
    // newest one that reached the other side by then, or NoneYet. How many the timer would judge lost (the limit
    // as read when each one's answer comes)
    private int Lost(RttTracker tracker, int ping, int updates) {
        var lost = 0;
        for (var n = 0; n < updates; n++) {
            _now = n * Every;
            tracker.OnSendPacket((ushort) n);
            // the other side starts one update later, so its first one answers before any of ours came
            var newest = n < 1 ? -1 : (n * Every - ping) / Every;
            if (n * Every < ping) {
                if (n >= 1) tracker.OnAckReceived(ReceivedWindow.NoneYet);
                continue;
            }

            if (_now - newest * Every > tracker.MaximumExpectedRtt) lost++;
            tracker.OnAckReceived((ushort) newest);
        }

        return lost;
    }

    [Fact]
    public void An_answer_to_nothing_measures_no_ping() {
        var tracker = new RttTracker(() => _now);
        Assert.Equal(0, Lost(tracker, 300, 600));
        Assert.InRange(tracker.AverageRtt, 290, 320);
    }

    [Fact]
    public void The_first_number_is_later_than_none() {
        Assert.True(ReceivedWindow.IsGreater(0, ReceivedWindow.NoneYet));
        Assert.True(ReceivedWindow.IsGreater(5, ReceivedWindow.NoneYet));
    }

    // a ping that rises from 20 to 300 ms: each answer is later than the limit of 200 ms, and still counts
    [Fact]
    public void Late_answers_bring_the_limit_up() {
        var tracker = new RttTracker(() => _now);
        for (ushort n = 0; n < 20; n++) {
            _now += 100;
            tracker.OnSendPacket(n);
            _now += n < 5 ? 20 : 300;
            tracker.OnAckReceived(n);
        }

        Assert.True(tracker.MaximumExpectedRtt > 300, $"the limit is {tracker.MaximumExpectedRtt} ms");
    }

    // both sides send every 17 ms; answers come ping ms late, but none in the hiccup's ms, whose answers all come at its end,
    // the newest first (UpdateManager.OnReceivePacket). An update waiting past the limit is judged lost at the next send
    private float Steady(int ping, int hiccup, int later = 0) {
        var tracker = new RttTracker(() => _now);
        var waiting = new List<ushort>();
        var lost = new HashSet<ushort>();
        const int updates = 1200, from = 1000;
        var most = 0f;
        for (var n = 0; n < updates; n++) {
            _now = n * Every;
            foreach (var w in waiting.Where(w => _now - w * Every > tracker.MaximumExpectedRtt && lost.Add(w))) tracker.OnLost(w);
            tracker.OnSendPacket((ushort) n);
            waiting.Add((ushort) n);
            if (n >= from && _now < from * Every + hiccup) continue;
            if (n == from && later > 0) ping = later;
            foreach (var w in waiting.Where(w => _now - w * Every >= ping).Reverse().ToList()) {
                tracker.OnAckReceived(w);
                waiting.Remove(w);
            }

            if (n >= from) most = System.Math.Max(most, tracker.SteadyRtt);
        }

        return most;
    }

    // over 500 ms the send rate falls to a third for 20 s (CongestionManager): not for one second without answers
    [Fact]
    public void A_short_hiccup_does_not_slow_the_sending() => Assert.InRange(Steady(100, 1000), 90, 300);

    [Fact]
    public void A_link_that_stays_slow_does() => Assert.InRange(Steady(600, 0), 550, 650);

    [Fact]
    public void A_link_that_turns_slow_does() => Assert.InRange(Steady(100, 0, 600), 501, 650);

    // the ones judged lost go first, as they are the oldest: none still to be answered is dropped for them
    [Fact]
    public void Lost_ones_are_dropped_before_newer_ones() {
        var tracker = new RttTracker(() => _now);
        for (ushort n = 0; n < 200; n++) {
            _now += Every;
            tracker.OnSendPacket(n);
            if (n < 100) tracker.OnLost(n);
        }

        tracker.OnAckReceived(100);
        Assert.Equal(99 * Every, tracker.AverageRtt);
    }

    // an update that is never answered stays until it is the oldest of 128; never a newer one goes for it, also as
    // the numbers start over
    [Fact]
    public void Only_the_oldest_is_dropped_when_too_many_wait() {
        var tracker = new RttTracker(() => _now);
        ushort n = 65400;
        for (var i = 0; i < 300; i++, n++) {
            _now += Every;
            tracker.OnSendPacket(n);
        }

        _now += 50;
        tracker.OnAckReceived((ushort) (n - 1));
        Assert.Equal(50, tracker.AverageRtt);
        tracker.OnAckReceived((ushort) (n - 100));
        Assert.NotEqual(50, tracker.AverageRtt);
    }
}
