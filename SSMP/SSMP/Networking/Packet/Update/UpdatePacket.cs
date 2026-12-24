using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Logging;
using SSMP.Networking.Packet.Data;

namespace SSMP.Networking.Packet.Update;

/// <summary>
/// Abstract base class for the update packet.
/// </summary>
/// <typeparam name="TPacketId"></typeparam>
internal abstract class UpdatePacket<TPacketId> : BasePacket<TPacketId> where TPacketId : Enum {
    /// <summary>
    /// The sequence number of this packet.
    /// </summary>
    public ushort Sequence { get; set; }

    /// <summary>
    /// The acknowledgement number of this packet.
    /// </summary>
    public ushort Ack { get; set; }

    /// <summary>
    /// An array containing booleans that indicate whether sequence number (Ack - x) is also acknowledged
    /// for the x-th value in the array.
    /// </summary>
    public bool[] AckField { get; private set; } = new bool[ConnectionManager.AckSize];

    /// <summary>
    /// Resend packet data indexed by sequence number it originates from.
    /// </summary>
    private readonly Dictionary<ushort, Dictionary<TPacketId, IPacketData>> _resendPacketData = new();

    /// <summary>
    /// Resend addon packet data indexed by sequence number it originates from.
    /// </summary>
    private readonly Dictionary<ushort, Dictionary<byte, AddonPacketData>> _resendAddonPacketData = new();

    /// <summary>
    /// Write header info into the given packet (sequence number, acknowledgement number and ack field).
    /// </summary>
    /// <param name="packet">The packet to write the header info into.</param>
    private void WriteHeaders(Packet packet) {
        packet.Write(Sequence);
        packet.Write(Ack);

        ulong ackFieldInt = 0;
        ulong currentFieldValue = 1;
        for (var i = 0; i < ConnectionManager.AckSize; i++) {
            if (AckField[i]) {
                ackFieldInt |= currentFieldValue;
            }

            currentFieldValue *= 2;
        }

        packet.Write(ackFieldInt);
    }

    /// <summary>
    /// Read header info from the given packet (sequence number, acknowledgement number and ack field).
    /// </summary>
    /// <param name="packet">The packet to read header info from.</param>
    private void ReadHeaders(Packet packet) {
        Sequence = packet.ReadUShort();
        Ack = packet.ReadUShort();

        // Reuse the AckField array if it's already allocated with the correct size.
        // This avoids allocating a new bool array on every single received packet, greatly reducing GC pressure.
        if (AckField.Length != ConnectionManager.AckSize) {
            AckField = new bool[ConnectionManager.AckSize];
        }

        var ackFieldInt = packet.ReadULong();
        ulong currentFieldValue = 1;
        for (var i = 0; i < ConnectionManager.AckSize; i++) {
            AckField[i] = (ackFieldInt & currentFieldValue) != 0;

            currentFieldValue *= 2;
        }
    }

    /// <inheritdoc />
    public override void CreatePacket(Packet packet) {
        WriteHeaders(packet);

        base.CreatePacket(packet);

        // Put the length of the resend data as an ushort in the packet
        var resendLength = (ushort) _resendPacketData.Count;
        if (_resendPacketData.Count > ushort.MaxValue) {
            resendLength = ushort.MaxValue;

            Logger.Error("Length of resend packet data dictionary does not fit in ushort");
        }

        packet.Write(resendLength);

        // Add each entry of lost data to resend to the packet
        foreach (var seqPacketDataPair in _resendPacketData) {
            var seq = seqPacketDataPair.Key;
            var packetData = seqPacketDataPair.Value;

            // Make sure to not put more resend data in the packet than we specified
            if (resendLength-- == 0) {
                break;
            }

            // First write the sequence number it belongs to
            packet.Write(seq);

            // Then write the reliable packet data and note that this packet now contains reliable data
            WritePacketData(packet, packetData);
            ContainsReliableData = true;
        }

        // Put the length of the addon resend data as an ushort in the packet
        resendLength = (ushort) _resendAddonPacketData.Count;
        if (_resendAddonPacketData.Count > ushort.MaxValue) {
            resendLength = ushort.MaxValue;

            Logger.Error("Length of addon resend packet data dictionary does not fit in ushort");
        }

        packet.Write(resendLength);

        // Add each entry of lost addon data to resend to the packet
        foreach (var seqAddonDictPair in _resendAddonPacketData) {
            var seq = seqAddonDictPair.Key;
            var addonDataDict = seqAddonDictPair.Value;

            // Make sure to not put more resend data in the packet than we specified
            if (resendLength-- == 0) {
                break;
            }

            // First write the sequence number it belongs to
            packet.Write(seq);

            // Then write the reliable addon data for all addons and note that this packet
            // now contains reliable data
            WriteAddonDataDict(packet, addonDataDict);
            ContainsReliableData = true;
        }

        packet.WriteLength();
    }

    /// <inheritdoc />
    public override bool ReadPacket(Packet packet) {
        // TODO: maybe get rid of exception catching in packet reading and rely on bool return values for all
        // packet reading methods (including Packet class)
        try {
            ReadHeaders(packet);
        } catch (Exception e) {
            Logger.Debug($"Exception while reading headers of packet:\n{e}");
            return false;
        }

        if (!base.ReadPacket(packet)) {
            return false;
        }

        try {
            // Read the length of the resend data
            var resendLength = packet.ReadUShort();

            while (resendLength-- > 0) {
                // Read the sequence number of the packet it was lost from
                var seq = packet.ReadUShort();

                // Create a new dictionary for the packet data and read the data from the packet into it
                var packetData = new Dictionary<TPacketId, IPacketData>();
                ReadPacketData(packet, packetData);

                // Input the data into the resend dictionary keyed by its sequence number
                _resendPacketData[seq] = packetData;
            }

            // Read the length of the addon resend data
            resendLength = packet.ReadUShort();

            while (resendLength-- > 0) {
                // Read the sequence number of the packet it was lost from
                var seq = packet.ReadUShort();

                // Create a new dictionary for the addon data and read the data from the packet into it
                var addonDataDict = new Dictionary<byte, AddonPacketData>();
                ReadAddonDataDict(packet, addonDataDict);

                // Input the dictionary into the resend dictionary keyed by its sequence number
                _resendAddonPacketData[seq] = addonDataDict;
            }
        } catch (Exception e) {
            Logger.Debug($"Exception while reading update packet resend data:\n{e}");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Set the reliable packet data contained in the lost packet as resend data in this one.
    /// </summary>
    /// <param name="lostPacket">The update packet instance that was lost.</param>
    /// <param name="arrived">(coop, ResendRules.Flat) Whether the packet sent under a sequence was acked: what the
    /// lost packet carried for it does not go again.</param>
    /// <param name="oldThrows">(coop, ResendRules.DropsOldThrows) Whether a newer update of an enemy's thrown
    /// objects went out after a packet number: that packet's go not again.</param>
    public void SetLostReliableData(
        UpdatePacket<TPacketId> lostPacket,
        Func<ushort, bool>? arrived = null,
        Func<ushort, ushort, bool>? oldThrows = null
    ) {
        // Retrieve the lost packet data: (coop, ResendRules.Flat) its own, not what it carried again
        var flat = ResendRules.Flat();
        var lostPacketData = flat ? lostPacket.NormalPacketData : lostPacket.GetPacketData();

        // Finally, put the packet data dictionary in the resend dictionary keyed by its sequence number
        var reliablePacketData = CopyReliableDataDict(
            lostPacketData,
            t => NormalPacketData.ContainsKey(t)
        );

        foreach (var (packetId, lostData) in lostPacketData) {
            if (lostData is not PacketDataCollection<ReliableEntityUpdate> lostEntityUpdates
                || !NormalPacketData.TryGetValue(packetId, out var currentData)
                || currentData is not PacketDataCollection<ReliableEntityUpdate> currentEntityUpdates) {
                continue;
            }

            var resendEntityUpdates = new PacketDataCollection<ReliableEntityUpdate>();
            var currentHostFsmDataByEntity = new Dictionary<ushort, IReadOnlyDictionary<byte, EntityHostFsmData>>();

            foreach (var currentEntityUpdate in currentEntityUpdates.DataInstances) {
                var reliableEntityUpdate = (ReliableEntityUpdate) currentEntityUpdate;
                if (reliableEntityUpdate.UpdateTypes.Contains(EntityUpdateType.HostFsm)) {
                    currentHostFsmDataByEntity[reliableEntityUpdate.Id] = reliableEntityUpdate.HostFsmData;
                }
            }

            foreach (var lostEntityUpdate in lostEntityUpdates.DataInstances) {
                var reliableEntityUpdate = (ReliableEntityUpdate) lostEntityUpdate;
                if (!currentHostFsmDataByEntity.TryGetValue(reliableEntityUpdate.Id, out var newerHostFsmData)
                    || !reliableEntityUpdate.UpdateTypes.Contains(EntityUpdateType.HostFsm)) {
                    resendEntityUpdates.DataInstances.Add(reliableEntityUpdate);
                    continue;
                }

                var reliableCopy = reliableEntityUpdate.CloneWithoutSupersededHostFsm(newerHostFsmData);
                if (reliableCopy != null) {
                    resendEntityUpdates.DataInstances.Add(reliableCopy);
                }
            }

            if (resendEntityUpdates.DataInstances.Count > 0) {
                reliablePacketData[packetId] = resendEntityUpdates;
            } else {
                reliablePacketData.Remove(packetId);
            }
        }

        // (coop, 0.7.1 K2) a list with one entry a player (the map icons) loses only the players' that have a newer one
        foreach (var (packetId, lostData) in lostPacketData) {
            if (lostData is not RawPacketDataCollection { DropReliableDataIfNewerExists: true } lostList
                || !NormalPacketData.TryGetValue(packetId, out var currentData)
                || currentData is not RawPacketDataCollection currentList) {
                continue;
            }

            var left = ResendRules.NotNewer(
                lostList.DataInstances.OfType<GenericClientData>(),
                currentList.DataInstances.OfType<GenericClientData>(),
                d => d.Id
            );
            if (left.Count == 0) continue;
            var list = (RawPacketDataCollection) Activator.CreateInstance(lostList.GetType())!;
            list.DataInstances.AddRange(left);
            reliablePacketData[packetId] = (IPacketData) list;
        }

        _resendPacketData[lostPacket.Sequence] = WithoutOldThrows(reliablePacketData, lostPacket.Sequence, oldThrows);

        // Retrieve the lost addon data
        var lostAddonData = flat ? lostPacket.AddonPacketData : lostPacket.GetAddonPacketData();
        // Create a new dictionary of addon data in which we store all reliable data from the lost packet
        // for all addons in the dictionary
        var toResendAddonData = new Dictionary<byte, AddonPacketData>();

        foreach (var idLostDataPair in lostAddonData) {
            var addonId = idLostDataPair.Key;
            var addonPacketData = idLostDataPair.Value;

            // Construct a new AddonPacketData instance that holds the reliable data only
            var newAddonPacketData = addonPacketData.GetEmptyCopy();
            newAddonPacketData.PacketData = CopyReliableDataDict(
                addonPacketData.PacketData,
                rawPacketId =>
                    AddonPacketData.TryGetValue(addonId, out var existingAddonData)
                    && existingAddonData.PacketData.ContainsKey(rawPacketId)
            );

            toResendAddonData[addonId] = newAddonPacketData;
        }

        // Put the addon data dictionary in the resend dictionary keyed by its sequence number
        _resendAddonPacketData[lostPacket.Sequence] = toResendAddonData;

        if (!flat) {
            return;
        }

        // (coop, ResendRules.Flat) what the lost packet carried again goes again under its own numbers
        // (another packet in flight that carried it can be judged lost after its ack came, and carry it on again)
        foreach (var (seq, data) in lostPacket._resendPacketData) {
            if (arrived?.Invoke(seq) != true) _resendPacketData.TryAdd(seq, WithoutOldThrows(data, seq, oldThrows));
        }

        foreach (var (seq, data) in lostPacket._resendAddonPacketData) {
            if (arrived?.Invoke(seq) != true) _resendAddonPacketData.TryAdd(seq, data);
        }
    }

    /// <summary>
    /// (coop, ResendRules.DropsOldThrows) The entities whose thrown objects this packet's own data updates.
    /// </summary>
    public IEnumerable<ushort> ThrownEntities() {
        foreach (var data in NormalPacketData.Values) {
            if (data is not PacketDataCollection<ReliableEntityUpdate> updates) continue;
            foreach (var instance in updates.DataInstances) {
                if (instance is ReliableEntityUpdate { HasThrown: true } update) yield return update.Id;
            }
        }
    }

    /// <summary>
    /// (coop, ResendRules.DropsOldThrows) A resend's data without the thrown objects a newer update of them
    /// superseded; the same dictionary when it has none.
    /// </summary>
    private static Dictionary<TPacketId, IPacketData> WithoutOldThrows(
        Dictionary<TPacketId, IPacketData> data,
        ushort sequence,
        Func<ushort, ushort, bool>? oldThrows
    ) {
        if (oldThrows == null) return data;
        Dictionary<TPacketId, IPacketData>? kept = null;
        foreach (var (packetId, packetData) in data) {
            if (packetData is not PacketDataCollection<ReliableEntityUpdate> updates) continue;
            var any = false;
            foreach (var instance in updates.DataInstances) {
                if (instance is ReliableEntityUpdate { HasThrown: true } u && oldThrows(u.Id, sequence)) {
                    any = true;
                    break;
                }
            }

            if (!any) continue;
            var left = new PacketDataCollection<ReliableEntityUpdate>();
            foreach (var instance in updates.DataInstances) {
                var update = (ReliableEntityUpdate) instance;
                if (!update.HasThrown || !oldThrows(update.Id, sequence)) {
                    left.DataInstances.Add(update);
                    continue;
                }

                var copy = update.CloneWithoutSupersededHostFsm(new Dictionary<byte, EntityHostFsmData>(), true);
                if (copy != null) left.DataInstances.Add(copy);
            }

            kept ??= new Dictionary<TPacketId, IPacketData>(data);
            if (left.DataInstances.Count > 0) {
                kept[packetId] = left;
            } else {
                kept.Remove(packetId);
            }
        }

        return kept ?? data;
    }

    /// <summary>
    /// (coop, ResendRules.Flat) A packet judged lost was acked after all: its data, and what it carried again, need
    /// not go again.
    /// </summary>
    /// <param name="arrived">The packet that was acked late.</param>
    public void DropArrived(UpdatePacket<TPacketId> arrived) {
        _resendPacketData.Remove(arrived.Sequence);
        _resendAddonPacketData.Remove(arrived.Sequence);
        foreach (var seq in arrived._resendPacketData.Keys) {
            _resendPacketData.Remove(seq);
        }

        foreach (var seq in arrived._resendAddonPacketData.Keys) {
            _resendAddonPacketData.Remove(seq);
        }
    }

    /// <summary>
    /// (coop, ResendRules.Recovers) Take all resends out, for an update too big to send with them.
    /// </summary>
    public void DropResendData() {
        _resendPacketData.Clear();
        _resendAddonPacketData.Clear();
    }

    /// <summary>
    /// Copy all reliable data in the given dictionary of lost packet data into a new dictionary.
    /// </summary>
    /// <param name="lostPacketData">The dictionary containing all packet data from a lost packet.</param>
    /// <param name="reliabilityCheck">Function that checks whether for a given key there is newer data
    /// available. If it returns true, lost data will be dropped.</param>
    /// <typeparam name="TKey">The key parameter of the dictionaries to copy.</typeparam>
    /// <returns>A new dictionary containing only the reliable data.</returns>
    private Dictionary<TKey, IPacketData> CopyReliableDataDict<TKey>(
        Dictionary<TKey, IPacketData> lostPacketData,
        Func<TKey, bool> reliabilityCheck
    ) {
        // Create a new dictionary of packet data in which we store all reliable data
        var reliablePacketData = new Dictionary<TKey, IPacketData>();

        foreach (var keyDataPair in lostPacketData) {
            var key = keyDataPair.Key;
            var data = keyDataPair.Value;

            // Check if the packet data is supposed to be reliable
            if (!data.IsReliable) {
                continue;
            }

            // Check whether we can drop it since a newer version of that data already exists
            if (data.DropReliableDataIfNewerExists && reliabilityCheck(key)) {
                continue;
            }

            // Logger.Info($"  Resending {data.GetType()} data");
            reliablePacketData[key] = data;
        }

        return reliablePacketData;
    }

    /// <inheritdoc />
    protected override void CacheAllPacketData() {
        base.CacheAllPacketData();

        void AddResendData<TKey>(
            Dictionary<TKey, IPacketData> dataDict,
            Dictionary<TKey, IPacketData> cachedData
        ) {
            foreach (var packetIdDataPair in dataDict) {
                // Get the ID and the data itself
                var packetId = packetIdDataPair.Key;
                var packetData = packetIdDataPair.Value;

                // Check whether for this ID there already exists data
                if (cachedData.TryGetValue(packetId, out var existingPacketData)) {
                    // If the existing data is a PacketDataCollection, we can simply add all the data instance to it
                    // If not, we simply discard the resent data, since it is older
                    if (existingPacketData is RawPacketDataCollection existingPacketDataCollection
                        && packetData is RawPacketDataCollection packetDataCollection) {
                        existingPacketDataCollection.DataInstances.AddRange(packetDataCollection.DataInstances);
                    }
                } else {
                    // If no data exists for this ID, we can simply set the resent data for that key
                    cachedData[packetId] = packetData;
                }
            }
        }

        // Iteratively add the resent packet data, but make sure to merge it with existing data
        foreach (var resentPacketData in _resendPacketData.Values) {
            AddResendData(resentPacketData, CachedAllPacketData!);
        }

        // Iteratively add the resent addon data, but make sure to merge it with existing data
        foreach (var resentAddonData in _resendAddonPacketData.Values) {
            foreach (var addonIdDataPair in resentAddonData) {
                var addonId = addonIdDataPair.Key;
                var addonPacketData = addonIdDataPair.Value;

                if (CachedAllAddonData!.TryGetValue(addonId, out var existingAddonPacketData)) {
                    AddResendData(addonPacketData.PacketData, existingAddonPacketData.PacketData);
                } else {
                    CachedAllAddonData[addonId] = addonPacketData;
                }
            }
        }

        IsAllPacketDataCached = true;
    }

    /// <summary>
    /// Drops resend data that is duplicate, i.e. that we already received in an earlier packet.
    /// </summary>
    /// <param name="received">Whether data first sent under a sequence number was already received
    /// (ReceivedWindow.Has).</param>
    public void DropDuplicateResendData(Func<ushort, bool> received) {
        // Handle packet data duplicates
        if (_resendPacketData.Count > 0) {
            foreach (var seq in _resendPacketData.Keys.Where(received).ToList()) {
                _resendPacketData.Remove(seq);
            }
        }

        // Handle addon data duplicates
        if (_resendAddonPacketData.Count > 0) {
            foreach (var seq in _resendAddonPacketData.Keys.Where(received).ToList()) {
                _resendAddonPacketData.Remove(seq);
            }
        }
    }

    /// <summary>
    /// (coop, 0.7.1 K2) Take this packet's own reliable data out: a resend of it was taken already, and this packet was
    /// only late.
    /// </summary>
    public void DropOwnReliableData() {
        foreach (var id in NormalPacketData.Where(p => p.Value.IsReliable).Select(p => p.Key).ToList()) {
            NormalPacketData.Remove(id);
        }

        foreach (var addon in AddonPacketData.Values) {
            foreach (var id in addon.PacketData.Where(p => p.Value.IsReliable).Select(p => p.Key).ToList()) {
                addon.PacketData.Remove(id);
            }
        }
    }

    /// <summary>(coop, print only) The sequence numbers of the resent packet data this packet carries.</summary>
    public IEnumerable<ushort> ResendNumbers => _resendPacketData.Keys;
}
