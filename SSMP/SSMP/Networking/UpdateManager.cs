using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using SSMP.Logging;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using SSMP.Networking.Transport.Common;

namespace SSMP.Networking;

/// <summary>
/// Class that manages sending the update packet. Has a simple congestion avoidance system to
/// avoid flooding the channel.
/// </summary>
internal abstract class UpdateManager<TOutgoing, TPacketId>
    where TOutgoing : UpdatePacket<TPacketId>, new()
    where TPacketId : Enum {
    /// <summary>
    /// The time in milliseconds to disconnect after not receiving any updates.
    /// </summary>
    private const int ConnectionTimeout = 5000;

    /// <summary>
    /// The MTU (maximum transfer unit) to use to send packets with. If the length of a packet exceeds this, we break
    /// it up into smaller packets before sending. This ensures that we control the breaking of packets in most
    /// cases and do not rely on smaller network devices for the breaking up as this could impact performance.
    /// This size is lower than the limit for DTLS packets, since there is a slight DTLS overhead for packets.
    /// </summary>
    private const int PacketMtu = 1200;

    /// <summary>
    /// Threshold for sequence number wrap-around detection.
    /// </summary>
    private const ushort SequenceWrapThreshold = 32768;

    /// <summary>
    /// The RTT tracker for measuring round-trip times.
    /// Lazily initialized only when transport requires sequencing.
    /// </summary>
    private RttTracker? _rttTracker;

    /// <summary>
    /// The reliability manager for packet loss detection and resending.
    /// Lazily initialized only when transport requires reliability.
    /// </summary>
    private ReliabilityManager<TOutgoing, TPacketId>? _reliabilityManager;

    /// <summary>
    /// The UDP congestion manager instance. Null if congestion management is disabled.
    /// Lazily initialized only when transport requires sequencing.
    /// </summary>
    private CongestionManager<TOutgoing, TPacketId>? _congestionManager;

    /// <summary>
    /// List containing sequence numbers that have been received within the ACK window.
    /// Uses linear lookups which is faster than HashSet for small collections (N=64).
    /// Lazily initialized only when transport requires sequencing.
    /// </summary>
    private List<ushort>? _receivedSequences;

    /// <summary>(coop) The packets received, by number, for dropping a resend whose first packet came already
    /// (<see cref="ReceivedWindow"/>); and the resend counts <see cref="CountResendsAgain"/> logs (print only). Read
    /// and written under <see cref="Lock"/>.</summary>
    private readonly ReceivedWindow _window = new();
    private long _resendsOutside;
    private long _resendsAgain;
    private long _resendsLogged;
    private DateTime _resendsLogAt;

    /// <summary>
    /// Thread for running the precise send loop.
    /// Replaces System.Timers.Timer for better consistency and reduced jitter.
    /// </summary>
    private Thread? _sendThread;

    /// <summary>
    /// Cancellation token source to stop the send loop safely.
    /// </summary>
    private CancellationTokenSource? _cancellationTokenSource;

    /// <summary>
    /// The timestamp of the last received packet.
    /// Used to check for connection timeouts.
    /// </summary>
    private DateTime _lastReceiveTime;

    /// <summary>
    /// Cached capability: whether the transport requires application-level sequencing.
    /// </summary>
    private bool _requiresSequencing = true;

    /// <summary>
    /// The last sent sequence number.
    /// </summary>
    private ushort _localSequence;

    /// <summary>
    /// (coop, ResendRules.Flat) By sequence: whether the packet sent under it was acked.
    /// </summary>
    private readonly bool[] _arrived = new bool[ushort.MaxValue + 1];

    /// <summary>(coop, ResendRules.DropsOldThrows) The number each entity's thrown objects last went out under;
    /// read and written under <see cref="Lock"/>.</summary>
    private readonly LatestThrows _latestThrows = new();

    /// <summary>
    /// The last received sequence number. (coop, 0.7.3) Before any came it is the one before 0: as 0 it answered the
    /// other side's first update before that one had come, which read as a ping near 0.
    /// </summary>
    private ushort _remoteSequence = ReceivedWindow.NoneYet;

    /// <summary>
    /// Whether this update manager is actually updating and sending packets.
    /// </summary>
    private bool _isUpdating;

    /// <summary>
    /// The transport sender instance to use to send packets.
    /// Can be either IEncryptedTransport (client-side) or IEncryptedTransportClient (server-side).
    /// </summary>
    private volatile object? _transportSender;

    /// <summary>
    /// The current update packet being assembled. Protected for subclass access.
    /// </summary>
    protected TOutgoing CurrentUpdatePacket { get; private set; }

    /// <summary>
    /// Lock object for synchronizing packet assembly. Protected for subclass access.
    /// </summary>
    protected object Lock { get; } = new();

    /// <summary>
    /// Lock object for serializing all transport writes to prevent concurrent/parallel socket writes.
    /// </summary>
    private readonly object _transportSendLock = new();

    /// <summary>
    /// (coop) The number of the last packet sent in pieces, so the receiver keeps each packet's pieces together.
    /// </summary>
    private int _pieceNumber;

    /// <summary>
    /// Whether the transport requires application-level reliability. Protected for subclass access.
    /// </summary>
    protected bool RequiresReliability { get; private set; } = true;

    /// <summary>
    /// Gets or sets the transport for client-side communication.
    /// Captures transport capabilities when set.
    /// </summary>
    public IEncryptedTransport? Transport {
        set {
            _transportSender = value;
            if (value == null) return;

            _requiresSequencing = value.RequiresSequencing;
            RequiresReliability = value.RequiresReliability;
            InitializeManagersIfNeeded();
        }
    }

    /// <summary>
    /// Sets the transport client for server-side communication.
    /// Captures transport capabilities when set.
    /// </summary>
    public IEncryptedTransportClient? TransportClient {
        set {
            _transportSender = value;
            if (value == null) return;

            _requiresSequencing = value.RequiresSequencing;
            RequiresReliability = value.RequiresReliability;
            InitializeManagersIfNeeded();
        }
    }

    /// <summary>
    /// Lazily initializes managers only when the transport requires them.
    /// RttTracker is always initialized for ping display, even for Steam.
    /// </summary>
    private void InitializeManagersIfNeeded() {
        // Always initialize RTT tracker for ping display (all transports)
        _rttTracker ??= new RttTracker();

        if (_requiresSequencing) {
            _receivedSequences ??= [];
            _congestionManager ??= new CongestionManager<TOutgoing, TPacketId>(this, _rttTracker);
        }

        if (RequiresReliability) {
            _reliabilityManager ??= new ReliabilityManager<TOutgoing, TPacketId>(this, _rttTracker);
        }
    }

    /// <summary>
    /// The current send rate in milliseconds between sending packets.
    /// </summary>
    public int CurrentSendRate { get; set; } = CongestionManager<TOutgoing, TPacketId>.HighSendRate;

    /// <summary>
    /// Moving average of round trip time (RTT) between sending and receiving a packet.
    /// Works for all transports including Steam.
    /// </summary>
    public int AverageRtt => _rttTracker != null ? (int) System.Math.Round(_rttTracker.AverageRtt) : 0;

    /// <summary>
    /// Event that is called when the client times out.
    /// </summary>
    public event Action? TimeoutEvent;

    /// <summary>
    /// Action to enqueue a packet for chunked sending.
    /// </summary>
    public Action<Packet.Packet>? EnqueueChunkPacketAction { get; set; }

    /// <summary>
    /// Enqueues a packet to be sent reliably as a chunk to the destination.
    /// </summary>
    /// <param name="packet">The packet to send.</param>
    public void SendChunkPacket(Packet.Packet packet) => EnqueueChunkPacketAction?.Invoke(packet);

    /// <summary>
    /// Construct the update manager with a UDP socket.
    /// </summary>
    protected UpdateManager() {
        CurrentUpdatePacket = new TOutgoing();
    }

    /// <summary>
    /// Start the update manager. This will start the send thread and heartbeat timer.
    /// </summary>
    public void StartUpdates() {
        _lastReceiveTime = DateTime.UtcNow;

        _cancellationTokenSource = new CancellationTokenSource();
        _sendThread = new Thread(SendLoop) {
            IsBackground = true,
            Name = "SSMP Send Loop",
            // (coop, 0.7) as the Steam transport's threads: on a PC at full load a normal one went up to 1.2 s without a
            // send, and a boss stood still and then jumped on the other screen (NOTES 2442). It sleeps between sends
            Priority = ThreadPriority.AboveNormal
        };
        _sendThread.Start();
        _isUpdating = true;
    }

    /// <summary>
    /// Stop sending the periodic UDP update packets after sending the current one.
    /// </summary>
    public void StopUpdates() {
        if (!_isUpdating) {
            return;
        }

        _isUpdating = false;

        Logger.Debug("Stopping UDP updates, sending last packet");
        // TODO: Split "flush final packet" from teardown so disconnect/shutdown does not depend on a synchronous
        // TODO: transport write on the caller thread.
        CreateAndSendPacket();
        _cancellationTokenSource?.Cancel();

        lock (Lock) {
            Monitor.PulseAll(Lock);
        }

        // Wait for thread to finish before disposing shared resources
        if (Thread.CurrentThread != _sendThread)
            _sendThread?.Join();

        _sendThread = null;
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = null;
    }

    /// <summary>
    /// Callback method for when a packet is received.
    /// </summary>
    /// <param name="packet">The received packet.</param>
    /// <typeparam name="TIncoming">The type of the incoming packet.</typeparam>
    /// <typeparam name="TOtherPacketId">The packet ID type of the incoming packet.</typeparam>
    public void OnReceivePacket<TIncoming, TOtherPacketId>(TIncoming packet)
        where TIncoming : UpdatePacket<TOtherPacketId>
        where TOtherPacketId : Enum {
        // Reset the connection timeout timer
        _lastReceiveTime = DateTime.UtcNow;

        // For Steam (no sequencing): Estimate RTT by completing the round-trip for last sent sequence.
        // Note: _localSequence is post-incremented after OnSendPacket, so the last sequence
        // that was tracked via OnSendPacket is (_localSequence - 1).
        if (!_requiresSequencing) {
            _rttTracker?.OnAckReceived((ushort) (_localSequence - 1));
            return;
        }

        // Transports requiring sequencing: Handle congestion, sequence tracking, and deduplication
        // Notify RTT tracker and reliability manager of received ACKs
        NotifyAckReceived(packet.Ack);

        // Process ACK field efficiently with cached reference
        var ackField = packet.AckField;
        for (ushort i = 0; i < ConnectionManager.AckSize; i++) {
            if ((ackField >> i & 1) != 0) {
                var sequenceToCheck = (ushort) (packet.Ack - i - 1);
                NotifyAckReceived(sequenceToCheck);
            }
        }

        // (coop, 0.7.1 K2) after the acks, so that one this packet acks is not judged
        _reliabilityManager?.OnAckField(packet.Ack, ackField);

        _congestionManager?.OnReceivePacket();
        var sequence = packet.Sequence;

        // Add sequence to received set and manage window size
        AddReceivedSequence(sequence);

        // Drop resend data whose first packet came already (ReceivedWindow)
        lock (Lock) {
            packet.DropDuplicateResendData(seq => _window.Has(_receivedSequences!, seq));
            // (coop, 0.7.1 K2) judged lost, sent again, and only late: its data is not taken a second time
            if (_window.CameResent(sequence)) {
                Logger.Info($"(coop) packet {sequence} came after its resend (latest {_remoteSequence}): its reliable data is dropped");
                packet.DropOwnReliableData();
            }

            foreach (var seq in packet.ResendNumbers) _window.TookResend(seq);
            CountResendsAgain(packet.ResendNumbers, sequence);
        }

        if (IsSequenceGreaterThan(sequence, _remoteSequence)) {
            _remoteSequence = sequence;
        } else {
            _reliabilityManager?.OnSwapped((ushort) (_remoteSequence - sequence));
        }
    }

    /// <summary>(coop) What the last update took and a little more: the next one's room, so that it grows no more.</summary>
    private int _room = 128;

    /// <summary>
    /// Creates an update packet with current data and sends it through the transport.
    /// For UDP: handles sequence numbers, ACK fields, and congestion management.
    /// For Steam: bypasses reliability features and sends packet directly.
    /// Automatically fragments packets that exceed MTU size.
    /// </summary>
    private void CreateAndSendPacket() {
        Packet.Packet rawPacket = null!;  // built below, or the update is left out
        TOutgoing packetToSend;

        lock (Lock) {
            BeforeSend();

            // (coop, 0.7.1 K2) the lost ones are judged here, before the build: their data goes in this update, not the
            // next. This update's thrown objects are noted first, so that older ones are left out of it
            foreach (var entity in CurrentUpdatePacket.ThrownEntities()) {
                _latestThrows.Note(entity, _localSequence);
            }

            if (RequiresReliability) _reliabilityManager?.CheckForLostPackets();

            // Transports requiring sequencing: Configure sequence and ACK data
            if (_requiresSequencing) {
                CurrentUpdatePacket.Sequence = _localSequence;
                CurrentUpdatePacket.Ack = _remoteSequence;
                // TODO: PopulateAckField is called while Lock is already held and still re-locks internally.
                // TODO: Flatten this re-entrant lock boundary in a dedicated concurrency cleanup pass.
                PopulateAckField();
            }

            // (coop, ResendRules) an update too big to send goes without its resends, or is left out
            if (!ResendRules.Built(
                    CurrentUpdatePacket,
                    p => {
                        rawPacket = new Packet.Packet(_room);
                        p.CreatePacket(rawPacket);
                    },
                    p => p.DropResendData(),
                    m => Logger.Error(m)
                )) {
                if (ResendRules.Recovers()) {
                    CurrentUpdatePacket = new TOutgoing();
                }

                return;
            }

            _room = System.Math.Min(rawPacket.Length + 32, PacketMtu);

            // Reset the packet by creating a new instance,
            // but keep the original instance for reliability data re-sending
            packetToSend = CurrentUpdatePacket;
            CurrentUpdatePacket = new TOutgoing();

            // (coop, 0.7.1 K2) the number is used up under the same lock: a slice (SendSlicePacket) sent between the
            // build and the count went out under this update's number too, and one of the two lost was never known
            // Track send time for RTT measurement (all transports)
            _arrived[_localSequence] = false;
            _rttTracker?.OnSendPacket(_localSequence);

            // Transports requiring sequencing: reliability
            if (_requiresSequencing && RequiresReliability) {
                _reliabilityManager!.OnSendPacket(_localSequence, packetToSend);
            }

            // For Steam: increment sequence for RTT tracking purposes only
            _localSequence++;

            // Pulse to wake up any threads waiting to set new slice data
            Monitor.PulseAll(Lock);
        }

        SendWithFragmentation(rawPacket, packetToSend.ContainsReliableData);
    }

    /// <summary>
    /// Populates the ACK field with acknowledgment bits for recently received packets.
    /// Each bit indicates whether a packet with that sequence number was received.
    /// Only used for UDP transports.
    /// Uses linear search (Contains) which is efficient for small size (N=64).
    /// </summary>
    private void PopulateAckField() {
        lock (Lock) {
            CurrentUpdatePacket.AckField = AckPicture();
        }
    }

    /// <summary>(coop) Which of the numbers before the newest received one came too, a bit each. Call it under the lock.</summary>
    private ulong AckPicture() {
        ulong field = 0;
        for (var i = 0; i < ConnectionManager.AckSize; i++) {
            if (_receivedSequences!.Contains((ushort) (_remoteSequence - i - 1))) field |= 1UL << i;
        }

        return field;
    }

    /// <summary>
    /// Adds a received sequence number to the tracking set and maintains window size.
    /// Removes sequences outside the ACK window to prevent unbounded growth.
    /// </summary>
    /// <param name="sequence">The sequence number to add.</param>
    private void AddReceivedSequence(ushort sequence) {
        lock (Lock) {
            ReceivedWindow.Add(_receivedSequences!, sequence, _remoteSequence);
            _window.Came(sequence);
        }
    }

    /// <summary>
    /// (coop, 0.6 test PC Task 4, print only) Counts the resends this packet still carries after the drop whose number
    /// is older than <see cref="ReceivedWindow.Kept"/> packets, and of those the ones whose first packet came here
    /// (read again as new), logging the totals at most once a second while they grow.
    /// </summary>
    private void CountResendsAgain(IEnumerable<ushort> resent, ushort sequence) {
        var oldest = (ushort) (_remoteSequence - ReceivedWindow.Kept);
        foreach (var seq in resent) {
            if (ReceivedWindow.IsGreater(seq, oldest)) continue;
            _resendsOutside++;
            var came = _window.CameAt(seq);
            if (came != 0 && _window.Count - came < 30000) _resendsAgain++;
        }

        if (_resendsOutside == _resendsLogged || DateTime.UtcNow < _resendsLogAt) return;
        _resendsLogged = _resendsOutside;
        _resendsLogAt = DateTime.UtcNow.AddSeconds(1);
        Logger.Info($"(coop) resends outside the window: {_resendsOutside} read in all, {_resendsAgain} of them " +
                    $"after their first packet came (packet {sequence}, latest {_remoteSequence})");
    }

    /// <summary>
    /// Sends a packet, in pieces with a header (<see cref="Pieces"/>) if it exceeds the MTU size, so a lost piece
    /// costs only this packet.
    /// </summary>
    /// <param name="packet">The packet to send, which may be sent in pieces if too large.</param>
    /// <param name="isReliable">Whether the packet data needs to be delivered reliably.</param>
    private void SendWithFragmentation(Packet.Packet packet, bool isReliable) {
        if (packet.Length <= PacketMtu) {
            SendPacket(packet, isReliable);
            return;
        }

        var number = (ushort) Interlocked.Increment(ref _pieceNumber);
        var reliably = Pieces.SendsReliably(isReliable, RequiresReliability);
        foreach (var piece in Pieces.Split(packet.ToArray(), number, PacketMtu)) {
            SendPacket(new Packet.Packet(piece), reliably);
        }
    }

    /// <summary>
    /// Notifies RTT tracker and reliability manager that an ACK was received for the given sequence.
    /// </summary>
    /// <param name="sequence">The acknowledged sequence number.</param>
    /// <summary>
    /// (coop, ResendRules.Flat) A packet judged lost was acked after all: what it carried need not go again.
    /// </summary>
    /// <param name="packet">The packet acked late.</param>
    public void OnLateAck(TOutgoing packet) {
        if (!ResendRules.Flat()) {
            return;
        }

        lock (Lock) {
            CurrentUpdatePacket.DropArrived(packet);
        }
    }

    /// <summary>
    /// (coop, ResendRules.Flat) Whether the packet sent under this sequence was acked: what it carried need not go
    /// again.
    /// </summary>
    protected bool Arrived(ushort sequence) => _arrived[sequence];

    /// <summary>
    /// (coop, ResendRules.DropsOldThrows) Whether a newer update of this entity's thrown objects went out after this
    /// packet number (called under <see cref="Lock"/>).
    /// </summary>
    protected bool OldThrows(ushort entity, ushort sequence) =>
        ResendRules.DropsOldThrows() && _latestThrows.Superseded(entity, sequence);

    private void NotifyAckReceived(ushort sequence) {
        _arrived[sequence] = true;
        _rttTracker?.OnAckReceived(sequence);
        _reliabilityManager?.OnAckReceived(sequence);
    }

    /// <summary>(coop, 0.7.1) Called under the lock as a reset clears the packet: a subclass drops what it gathered.
    /// </summary>
    protected virtual void OnReset() {
    }

    /// <summary>
    /// Resets the update manager state, clearing queues and sequences.
    /// </summary>
    public void Reset() {
        StopUpdates();

        lock (Lock) {
            _receivedSequences?.Clear();
            _window.Clear();
            _localSequence = 0;
            _remoteSequence = ReceivedWindow.NoneYet;
            Array.Clear(_arrived, 0, _arrived.Length);
            _latestThrows.Clear();
            CurrentUpdatePacket = new TOutgoing();
            OnReset();

            _rttTracker?.Reset();

            if (RequiresReliability && _rttTracker != null) {
                _reliabilityManager = new ReliabilityManager<TOutgoing, TPacketId>(this, _rttTracker);
            }

            if (_requiresSequencing && _rttTracker != null) {
                _congestionManager = new CongestionManager<TOutgoing, TPacketId>(this, _rttTracker);
            }
        }
    }

    /// <summary>
    /// Precision loop running on a dedicated thread to send updates at regular intervals.
    /// Uses ManualResetEventSlim for efficient waiting with cancellation support.
    /// </summary>
    private void SendLoop() {
        var stopwatch = Stopwatch.StartNew();
        var nextSendTime = stopwatch.ElapsedMilliseconds;
        using var waitHandle = new ManualResetEventSlim(false);
        var cts = _cancellationTokenSource;
        if (cts == null) {
            return;
        }

        var token = cts.Token;

        // Safety constant: how many ms can we fall behind before giving up?
        const long maxLagMS = 500;

        while (!token.IsCancellationRequested) {
            try {
                var currentTime = stopwatch.ElapsedMilliseconds;

                // Drift correction: if we fell too far behind (e.g. system freeze), reset to now
                if (currentTime > nextSendTime + maxLagMS) {
                    nextSendTime = currentTime;
                }

                var waitTime = nextSendTime - currentTime;
                if (waitTime > 0) {
                    try {
                        waitHandle.Wait((int) waitTime, token);
                    } catch (OperationCanceledException) {
                        break;
                    }
                }

                // Check for connection timeout
                // We use DateTime.UtcNow which is consistent with _lastReceiveTime
                if ((DateTime.UtcNow - _lastReceiveTime).TotalMilliseconds > ConnectionTimeout) {
                    TimeoutEvent?.Invoke();
                    // We don't break immediately, we might want to let the user decide via the event (e.g. disconnect)
                    // usually the event handler will call Disconnect() which stops updates.
                    // However, we must stop checking to avoid spamming the event in this loop.
                    break;
                }

                // Send Packet
                CreateAndSendPacket();

                // Calculate next target time
                // Add CurrentSendRate to preserve cadence and avoid drift
                nextSendTime += CurrentSendRate;
            } catch (Exception e) {
                Logger.Error($"Critical error in SendLoop: {e}");
                // If an error occurs, we still advance the target time to maintain cadence.
                nextSendTime += CurrentSendRate;
            }
        }
    }

    /// <summary>
    /// Check whether the first given sequence number is greater than the second given sequence number.
    /// Accounts for sequence number wrap-around, by inverse comparison if differences are larger than half
    /// of the sequence number space.
    /// </summary>
    /// <param name="sequence1">The first sequence number to compare.</param>
    /// <param name="sequence2">The second sequence number to compare.</param>
    /// <returns>True if the first sequence number is greater than the second sequence number.</returns>
    private static bool IsSequenceGreaterThan(ushort sequence1, ushort sequence2) {
        return (sequence1 > sequence2 && sequence1 - sequence2 <= SequenceWrapThreshold) ||
               (sequence1 < sequence2 && sequence2 - sequence1 > SequenceWrapThreshold);
    }

    /// <summary>
    /// Resend the given packet that was (supposedly) lost by adding data that needs to be reliable to the
    /// current update packet.
    /// </summary>
    /// <param name="lostPacket">The packet instance that was lost.</param>
    public abstract void ResendReliableData(TOutgoing lostPacket);

    /// <summary>(coop, 0.7) Called under <see cref="Lock"/> as each packet is built, before it goes (AnimationRepeats).</summary>
    protected virtual void BeforeSend() {
    }

    /// <summary>
    /// Sends the given packet over the corresponding medium.
    /// </summary>
    /// <param name="packet">The raw packet instance.</param>
    /// <param name="isReliable">Whether the packet contains reliable data.</param>
    private void SendPacket(Packet.Packet packet, bool isReliable) {
        var buffer = packet.ToArray();
        var length = buffer.Length;

        lock (_transportSendLock) {
            switch (_transportSender) {
                case IReliableTransport reliableTransport when isReliable:
                    reliableTransport.SendReliable(buffer, 0, length);
                    break;

                case IEncryptedTransport transport:
                    transport.Send(buffer, 0, length);
                    break;

                case IReliableTransportClient reliableTransportClient when isReliable:
                    reliableTransportClient.SendReliable(buffer, 0, length);
                    break;

                case IEncryptedTransportClient transportClient:
                    transportClient.Send(buffer, 0, length);
                    break;
            }
        }
    }

    /// <summary>
    /// Set (non-collection) addon data to be networked for the addon with the given ID.
    /// </summary>
    /// <param name="addonId">The ID of the addon.</param>
    /// <param name="packetId">The ID of the packet data.</param>
    /// <param name="packetIdSize">The size of the packet ID space.</param>
    /// <param name="packetData">The packet data to send.</param>
    public void SetAddonData(
        byte addonId,
        byte packetId,
        byte packetIdSize,
        IPacketData packetData
    ) {
        lock (Lock) {
            Packet.Packet.ValidateSize(packetData);
            var addonPacketData = GetOrCreateAddonPacketData(addonId, packetIdSize);
            addonPacketData.PacketData[packetId] = packetData;
        }
    }

    /// <summary>
    /// Set addon data as a collection to be networked for the addon with the given ID.
    /// </summary>
    /// <param name="addonId">The ID of the addon.</param>
    /// <param name="packetId">The ID of the packet data.</param>
    /// <param name="packetIdSize">The size of the packet ID space.</param>
    /// <param name="packetData">The packet data to send.</param>
    /// <typeparam name="TPacketData">The type of the packet data in the collection.</typeparam>
    /// <exception cref="InvalidOperationException">Thrown if the packet data could not be added.</exception>
    public void SetAddonDataAsCollection<TPacketData>(
        byte addonId,
        byte packetId,
        byte packetIdSize,
        TPacketData packetData
    ) where TPacketData : IPacketData, new() {
        lock (Lock) {
            var addonPacketData = GetOrCreateAddonPacketData(addonId, packetIdSize);
            var isNew = false;

            if (!addonPacketData.PacketData.TryGetValue(packetId, out var existingPacketData)) {
                existingPacketData = new PacketDataCollection<TPacketData>();
                addonPacketData.PacketData[packetId] = existingPacketData;
                isNew = true;
            }

            if (existingPacketData is not RawPacketDataCollection existingDataCollection) {
                throw new InvalidOperationException("Could not add addon data with existing non-collection data");
            }

            var previousCount = existingDataCollection.DataInstances.Count;
            if (packetData is RawPacketDataCollection packetDataAsCollection) {
                existingDataCollection.DataInstances.AddRange(packetDataAsCollection.DataInstances);
            } else {
                existingDataCollection.DataInstances.Add(packetData);
            }

            try {
                Packet.Packet.ValidateSize(existingPacketData);
            } catch {
                var addedCount = existingDataCollection.DataInstances.Count - previousCount;
                if (addedCount > 0) {
                    existingDataCollection.DataInstances.RemoveRange(previousCount, addedCount);
                }

                if (isNew) {
                    addonPacketData.PacketData.Remove(packetId);
                }

                throw;
            }
        }
    }

    /// <summary>
    /// Either get or create an AddonPacketData instance for the given addon.
    /// </summary>
    /// <param name="addonId">The ID of the addon.</param>
    /// <param name="packetIdSize">The size of the packet ID space.</param>
    /// <returns>The addon packet data instance.</returns>
    private AddonPacketData GetOrCreateAddonPacketData(byte addonId, byte packetIdSize) {
        if (CurrentUpdatePacket.TryGetSendingAddonPacketData(addonId, out var addonPacketData)) {
            return addonPacketData;
        }

        addonPacketData = new AddonPacketData(packetIdSize);
        CurrentUpdatePacket.SetSendingAddonPacketData(addonId, addonPacketData);
        return addonPacketData;
    }

    /// <summary>
    /// Sends a slice packet immediately, bypassing the gameplay send loop.
    /// </summary>
    protected void SendSlicePacket(TOutgoing slicePacket) {
        var rawPacket = new Packet.Packet();
        lock (Lock) {
            if (_requiresSequencing) {
                slicePacket.Sequence = _localSequence;
                slicePacket.Ack = _remoteSequence;
                slicePacket.AckField = AckPicture();
            }

            try {
                slicePacket.CreatePacket(rawPacket);
            } catch (Exception e) {
                Logger.Error($"Failed to create slice packet: {e}");
                return;
            }

            if (_requiresSequencing)
                _localSequence++;
        }

        SendPacket(rawPacket, slicePacket.ContainsReliableData);
    }
}
