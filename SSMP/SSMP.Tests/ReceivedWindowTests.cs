using System.Collections.Generic;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

public class ReceivedWindowTests {
    private readonly List<ushort> _received = new();
    private readonly ReceivedWindow _window = new();
    private ushort _latest;

    // Packets first to last come in order (skipping one if given), as UpdateManager.OnReceivePacket takes them
    private void Receive(int first, int last, int skip = -1) {
        for (var n = first; n <= last; n++) {
            var seq = (ushort) n;
            if (n == skip) continue;
            ReceivedWindow.Add(_received, seq, _latest);
            _window.Came(seq);
            if (ReceivedWindow.IsGreater(seq, _latest)) _latest = seq;
        }
    }

    [Fact]
    public void A_resend_of_a_packet_that_came_10_packets_back_is_dropped() {
        Receive(0, 10);
        Assert.True(_window.Has(_received, 1));
    }

    [Fact]
    public void A_resend_of_a_packet_that_came_240_packets_back_is_dropped() {
        // net_backlog's storm: every packet judged lost, the friend's acks 240 packets (about 4 s) late, so the host
        // resends packet 1's data until packet 241 (opt-191 I: the friend's Spinner AtkBell 1812 times, the host's 45)
        Receive(0, 241);
        Assert.True(_window.Has(_received, 1), "packet 1's resend would be read again as new");
    }

    [Fact]
    public void A_packet_that_never_came_is_not_dropped() {
        Receive(0, 10);
        Assert.False(_window.Has(_received, 11));
    }

    [Fact]
    public void A_number_that_came_only_before_the_wrap_is_not_dropped() {
        // packet 5 came 65536 packets ago; this time round it was lost, so its resend is new
        Receive(0, 65535);
        Receive(0, 10, skip: 5);
        Assert.False(_window.Has(_received, 5));
        Assert.True(_window.Has(_received, 6));
    }

    // (0.7.1 K2) an update judged lost that was only late: its data comes twice, and is taken once
    [Fact]
    public void A_late_update_after_its_resend_is_known() {
        var window = new ReceivedWindow();
        window.Came(10);
        window.TookResend(7);
        Assert.True(window.CameResent(7));
        Assert.False(window.CameResent(8));
    }

    [Fact]
    public void A_second_resend_of_one_update_is_dropped() {
        var window = new ReceivedWindow();
        window.Came(10);
        window.TookResend(7);
        Assert.True(window.Has([], 7));
    }

    [Fact]
    public void A_resend_is_forgotten_as_a_packet_is() {
        var window = new ReceivedWindow();
        window.Came(10);
        window.TookResend(7);
        Assert.True(window.CameResent(7));
        for (var i = 0; i < ReceivedWindow.ResendKept; i++) window.Came((ushort) (11 + i));
        Assert.False(window.CameResent(7));
        Assert.False(window.Has([], 7));
    }
}
