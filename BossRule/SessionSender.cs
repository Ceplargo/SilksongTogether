using System;
using SSMP.Api.Client.Networking;
using SSMP.Networking.Packet;

namespace BossRule;

/// <summary>
/// (0.7.2) This add-on's sender, silent without a connection: SSMP's own throws there, and most sends run inside a patch
/// of the game's code or a disconnect's clean-up, which then stopped half way in a save played alone (Dock_15's steam
/// door, Lace's Silk Heart) and after a connection lost while a boss waited (the game hung on its way to the menu).
/// </summary>
internal sealed class SessionSender(IClientAddonNetworkSender<BossPacketId> sender, Func<BossPacketId, bool> offline)
    : IClientAddonNetworkSender<BossPacketId> {
    public void SendSingleData(BossPacketId packetId, IPacketData packetData) {
        if (!offline(packetId)) sender.SendSingleData(packetId, packetData);
    }

    public void SendCollectionData<TPacketData>(BossPacketId packetId, TPacketData packetData) where TPacketData : IPacketData, new() {
        if (!offline(packetId)) sender.SendCollectionData(packetId, packetData);
    }

    public void SendChunkData(BossPacketId packetId, IPacketData packetData) {
        if (!offline(packetId)) sender.SendChunkData(packetId, packetData);
    }
}
