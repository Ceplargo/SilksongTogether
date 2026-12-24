using System.Collections.Generic;
using SSMP.Networking;
using Xunit;

namespace SSMP.Tests;

// 0.7.1: one frame's entity data reaches one packet (decision "2026-12-12 Per-frame entity sends ship in 0.7.1"; the Ant
// Queen's sickle loop, 124551-sweep-pair5: a send between two actions of one host frame split it)
public class FrameSendsTests {
    // the update manager, as far as these tests go: packets, the last one current; a send starts a new one
    private readonly List<List<int>> _packets = [[]];
    private readonly object _lock = new();
    private FrameSends<int> Sends() => new(_lock, item => _packets[^1].Add(item));
    private void Send() => _packets.Add([]);

    [Fact]
    public void A_send_between_two_items_of_a_frame_leaves_them_in_one_packet() {
        var sends = Sends();
        sends.Add(1, true);
        sends.Add(2, true);
        Send();
        sends.Add(3, true);
        sends.Flush();
        Assert.Equal([[], [1, 2, 3]], _packets);
    }

    [Fact]
    public void Nothing_gathered_reaches_the_packet_before_the_flush() {
        var sends = Sends();
        sends.Add(1, true);
        Assert.Empty(_packets[0]);
        sends.Flush();
        Assert.Equal([1], _packets[0]);
    }

    [Fact]
    public void An_item_added_while_not_gathering_goes_at_once() {
        var sends = Sends();
        sends.Add(1, false);
        Assert.Equal([1], _packets[0]);
    }

    [Fact]
    public void A_flush_hands_each_item_over_once() {
        var sends = Sends();
        sends.Add(1, true);
        sends.Flush();
        sends.Flush();
        Assert.Equal([1], _packets[0]);
    }

    [Fact]
    public void A_cleared_frame_sends_nothing() {
        var sends = Sends();
        sends.Add(1, true);
        sends.Clear();
        sends.Flush();
        Assert.Empty(_packets[0]);
    }
}
