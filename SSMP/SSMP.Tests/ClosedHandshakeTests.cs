using System;
using System.Threading.Tasks;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;
using SSMP.Networking.Transport.UDP;
using Xunit;

namespace SSMP.Networking.Transport.UDP {
    /// <summary>The name UdpDatagramTransport logs with; the class itself needs the game.</summary>
    internal class UdpEncryptedTransport;
}

// (coop, 0.7.3's gate, NOTES 3933) a packet from a client that had left began a handshake nobody answered. The server closed
// its transport, whose Receive then came back at once with nothing: the handshake asked again without a wait, a processor
// core each, until the game was closed
public class ClosedHandshakeTests {
    [Fact]
    public async Task A_handshake_ends_as_its_transport_closes() {
        var transport = new ServersOwn();
        var ended = Task.Run(() => {
            try {
                new DtlsServerProtocol().Accept(new Quiet(), transport);
            } catch (Exception) {
                // any end will do
            }
        });
        await Task.Delay(200);
        Assert.False(ended.IsCompleted);  // it waits for the client's hello
        transport.Close();
        Assert.Same(ended, await Task.WhenAny(ended, Task.Delay(3000)));
    }

    // no throw there: the client's receive loop catches nothing
    [Fact]
    public void Only_a_closed_server_transport_throws() {
        Assert.Equal(-1, new ServersOwn().Receive(new byte[8], 0, 8, 10));
        var clients = new Empty();
        clients.Close();
        Assert.Equal(-1, clients.Receive(new byte[8], 0, 8, 10));
    }

    private class Empty : UdpDatagramTransport {
        public override int GetReceiveLimit() => 1400;
        public override int GetSendLimit() => 1400;
        public override void Send(byte[] buf, int off, int len) { }
    }

    private sealed class ServersOwn : Empty {
        protected override bool ThrowsOnceClosed => true;
    }

    /// <summary>A server that gets no hello, so it is never asked for a certificate.</summary>
    private sealed class Quiet() : DefaultTlsServer(new BcTlsCrypto());
}
