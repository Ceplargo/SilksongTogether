using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using Org.BouncyCastle.Tls;
using SSMP.Logging;

namespace SSMP.Networking.Transport.UDP;

/// <summary>
/// Abstract base class of the client and server datagram transports for DTLS over UDP.
/// </summary>
internal abstract class UdpDatagramTransport : DatagramTransport {

    /// <summary>
    /// (coop) Whether this transport is closed, which ends a waiting read. Written under the queue's lock.
    /// </summary>
    private volatile bool _closed;

    /// <summary>
    /// (coop) Whether this transport is gone: only then does it refuse packets, which has the server take their sender for a
    /// new connection. One only closed takes them still, and nobody reads them.
    /// </summary>
    private volatile bool _disposed;
    
    /// <summary>
    /// Cached fully qualified type name used in diagnostics so logging does not repeatedly resolve it via reflection.
    /// </summary>
    private const string TypeName = nameof(UdpEncryptedTransport);

    /// <summary>
    /// A thread-safe queue of complete UDP datagrams handed off from the socket receive loop to DTLS.
    /// Each entry represents exactly one received datagram and must never be treated as a stream fragment.
    /// (coop) A plain queue behind its own lock: a BlockingCollection makes about 600 bytes of new objects for every wait
    /// with a token, twice a packet's round trip in a hosting game (NOTES 4003).
    /// </summary>
    private readonly Queue<ReceivedData> _received = new();

    /// <summary>
    /// (coop) Whether a read after the close throws. A handshake reads until it has its answer, and one whose transport
    /// only came back empty at once went on for ever, on a processor core of its own.
    /// </summary>
    protected virtual bool ThrowsOnceClosed => false;

    /// <summary>
    /// Called by the DTLS stack to dequeue a single datagram and copy it into <paramref name="buf"/>.
    /// If no datagram is available within <paramref name="waitMillis"/>, or if the transport is shutting down,
    /// the method returns <c>-1</c>.
    /// <para><b>Contract:</b></para>
    /// <list type="bullet">
    ///   <item><description>Each <see cref="ReceivedData"/> entry is one full UDP datagram.</description></item>
    ///   <item><description>Callers must pass a buffer of at least <see cref="GetReceiveLimit"/> bytes.</description></item>
    ///   <item><description>Producers must enqueue datagrams no larger than <see cref="GetReceiveLimit"/>.</description></item>
    /// </list>
    /// <para><b>Edge case behavior:</b></para>
    /// <list type="bullet">
    ///   <item><description>If <paramref name="len"/> is smaller than the queued datagram, only the fitting prefix is copied.</description></item>
    ///   <item><description>The remaining bytes are discarded and logged loudly and not re-queued.</description></item>
    /// </list>
    /// <para>
    /// Discard is intentional: UDP/DTLS has datagram semantics, not stream semantics. Re-queuing a tail would
    /// splice it into the next read and corrupt the receive flow. In normal operation this branch is never hit,
    /// because outbound packets are fragmented below 1200 bytes to leave headroom for DTLS overhead under the
    /// cap defined by <see cref="Networking.Client.DtlsClient.MaxPacketSize"/>.
    /// </para>
    /// </summary>
    /// <param name="buf">Destination buffer for the received datagram bytes.</param>
    /// <param name="off">Offset within <paramref name="buf"/> at which to begin writing.</param>
    /// <param name="len">Usable capacity of <paramref name="buf"/> starting at <paramref name="off"/>.</param>
    /// <param name="waitMillis">Milliseconds to block waiting for a datagram before timing out.</param>
    /// <returns>
    /// Number of bytes copied into <paramref name="buf"/>, or <c>-1</c> if the wait timed out or the transport
    /// was canceled/disposed.
    /// </returns>
    public int Receive(byte[] buf, int off, int len, int waitMillis) {
        if (_closed) {
            if (ThrowsOnceClosed) throw new TlsFatalAlert(AlertDescription.internal_error);
            return -1;
        }

        if (Take(waitMillis) is not { } data) return -1;

        if (data.Length > len) {
            Logger.Error(
                $"DTLS receive buffer smaller than queued datagram in {GetType().FullName}. " +
                $"Truncating datagram to preserve UDP semantics. packetLength={data.Length}, " +
                $"availableLength={len}, bufferLength={buf.Length}, offset={off}, " +
                $"receiveLimit={GetReceiveLimit()}, sendLimit={GetSendLimit()}, " +
                $"threadId={Environment.CurrentManagedThreadId}"
            );
        }

        // Clamp to available buffer space and drop any excess. Re-queuing the remainder would turn a datagram
        // transport into a fake byte stream and corrupt the next DTLS read.
        var bytesToCopy = System.Math.Min(data.Length, len);
        Array.Copy(data.Buffer, 0, buf, off, bytesToCopy);
        return bytesToCopy;
    }

    /// <summary>
    /// (coop) The next datagram, waited for that long (below 0: without an end), or null: none came, or it was closed.
    /// </summary>
    private ReceivedData? Take(int waitMillis) {
        var start = Environment.TickCount;
        lock (_received) {
            while (!_closed) {
                if (_received.Count > 0) return _received.Dequeue();
                var left = waitMillis < 0 ? Timeout.Infinite : waitMillis - (Environment.TickCount - start);
                if (left <= 0 && waitMillis >= 0) return null;
                Monitor.Wait(_received, left);
            }
        }

        return null;
    }

    /// <summary>
    /// Validates and enqueues one complete received datagram for later DTLS consumption.
    /// This is the producer-side choke point for enforcing the receive contract.
    /// </summary>
    /// <param name="buffer">Backing buffer containing the datagram bytes.</param>
    /// <param name="length">Number of valid bytes in <paramref name="buffer"/>.</param>
    /// <param name="cancellationToken">Cancellation token for the enqueue operation.</param>
    /// <param name="source">Human-readable source context for diagnostics.</param>
    /// <returns><see langword="true"/> if the datagram was enqueued; otherwise <see langword="false"/>.</returns>
    public bool TryEnqueueReceivedData(
        byte[] buffer, 
        int length, 
        CancellationToken cancellationToken, 
        [CallerMemberName] string source = ""
    ) {
        // Unsigned cast collapses the negative-length and exceeds-buffer checks into one branch.
        // A negative length wraps to a large uint, which is always bigger than the buffer.Length.
        if ((uint) length > (uint) buffer.Length) {
            Logger.Error(
                $"Refusing to enqueue datagram with invalid length in {TypeName}. " +
                $"source={source}, length={length}, bufferLength={buffer.Length}"
            );
            return false;
        }

        var receiveLimit = GetReceiveLimit();
        if (length > receiveLimit) {
            Logger.Error(
                $"Refusing to enqueue datagram larger than receive limit in {TypeName}. " +
                $"source={source}, length={length}, receiveLimit={receiveLimit}"
            );
            return false;
        }

        if (_disposed || cancellationToken.IsCancellationRequested) return false;
        lock (_received) {
            _received.Enqueue(new ReceivedData { Buffer = buffer, Length = length });
            Monitor.Pulse(_received);
        }

        return true;
    }

    /// <summary>
    /// The maximum number of bytes to receive in a single call to <see cref="Receive"/>.
    /// </summary>
    /// <returns>The maximum number of bytes that can be received.</returns>
    public abstract int GetReceiveLimit();

    /// <summary>
    /// The maximum number of bytes to send in a single call to <see cref="Send"/>.
    /// </summary>
    /// <returns>The maximum number of bytes that can be sent.</returns>
    public abstract int GetSendLimit();

    /// <summary>
    /// This method is called whenever the corresponding DtlsTransport's Send is called.
    /// </summary>
    /// <param name="buf">Byte array containing the bytes to send.</param>
    /// <param name="off">The offset in the buffer at which to start sending bytes.</param>
    /// <param name="len">The number of bytes to send.</param>
    public abstract void Send(byte[] buf, int off, int len);

    /// <summary>
    /// Cleanup login for when this transport channel should be closed.
    /// </summary>
    public void Close() {
        lock (_received) {
            _closed = true;
            Monitor.PulseAll(_received);
        }
    }
    
    /// <summary>
    /// (coop) Nothing to free any more; one never closed is closed, so that no read waits on.
    /// </summary>
    public void Dispose() {
        _disposed = true;
        Close();
    }
    
    /// <summary>
    /// One received UDP datagram.
    /// <see cref="Length"/> may be smaller than <see cref="Buffer"/>.Length, but it must never describe bytes from
    /// more than one datagram.
    /// </summary>
    public class ReceivedData {
        /// <summary>
        /// Byte array containing the data.
        /// </summary>
        public required byte[] Buffer { get; init; }
        /// <summary>
        /// The number of bytes in the buffer.
        /// </summary>
        public required int Length { get; init; }
    }
}
