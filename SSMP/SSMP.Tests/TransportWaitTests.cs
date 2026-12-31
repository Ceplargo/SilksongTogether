using System;
using System.Threading;
using System.Threading.Tasks;
using SSMP.Networking.Transport.UDP;
using Xunit;

namespace SSMP.Tests;

// (coop, 0.7.4, NOTES 4207) the read each encrypted connection waits in, for a packet or for its close
public class TransportWaitTests {
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(2);
    private readonly Datagrams _transport = new();
    private readonly byte[] _read = new byte[8];

    private Task<int> Waiting(int ms) {
        var read = Task.Factory.StartNew(() => _transport.Receive(_read, 0, 8, ms), TaskCreationOptions.LongRunning);
        Thread.Sleep(100);
        Assert.False(read.IsCompleted);
        return read;
    }

    private bool Came(byte value, CancellationToken token = default) =>
        _transport.TryEnqueueReceivedData([value, value], 2, token);

    [Fact]
    public async Task A_packet_wakes_a_waiting_read() {
        var read = Waiting(20000);
        Assert.True(Came(7));
        Assert.Equal(2, await read.WaitAsync(Soon));
        Assert.Equal(7, _read[1]);
    }

    [Fact]
    public async Task A_close_wakes_a_waiting_read() {
        var read = Waiting(20000);
        _transport.Close();
        Assert.Equal(-1, await read.WaitAsync(Soon));
    }

    [Fact]
    public void A_read_with_nothing_there_waits_its_time_and_no_longer() {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(-1, _transport.Receive(_read, 0, 8, 100));
        Assert.InRange(clock.ElapsedMilliseconds, 80, 2000);
        Assert.Equal(-1, _transport.Receive(_read, 0, 8, 0));
    }

    [Fact]
    public void Packets_are_read_in_the_order_they_came() {
        for (byte i = 1; i <= 3; i++) Assert.True(Came(i));
        for (byte i = 1; i <= 3; i++) {
            Assert.Equal(2, _transport.Receive(_read, 0, 8, 100));
            Assert.Equal(i, _read[0]);
        }
    }

    [Fact]
    public void A_stopped_or_disposed_one_takes_no_packet() {
        Assert.False(Came(1, new CancellationToken(true)));
        _transport.Close();
        Assert.True(Came(1));  // refused, the server would take its sender for a new player
        Assert.Equal(-1, _transport.Receive(_read, 0, 8, 100));
        _transport.Dispose();
        Assert.False(Came(1));
        Assert.Equal(-1, _transport.Receive(_read, 0, 8, 100));
    }

    [Fact]
    public void A_wait_makes_nothing_new() {
        Assert.Equal(-1, _transport.Receive(_read, 0, 8, 1));
        var least = long.MaxValue;  // a collection by another test in a round counts this thread's unused room as made
        for (var round = 0; round < 5; round++) {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 20; i++) _transport.Receive(_read, 0, 8, 1);
            least = System.Math.Min(least, (GC.GetAllocatedBytesForCurrentThread() - before) / 20);
        }

        Assert.InRange(least, 0, 60);
    }

    private sealed class Datagrams : UdpDatagramTransport {
        public override int GetReceiveLimit() => 1400;
        public override int GetSendLimit() => 1400;
        public override void Send(byte[] buf, int off, int len) { }
    }
}
