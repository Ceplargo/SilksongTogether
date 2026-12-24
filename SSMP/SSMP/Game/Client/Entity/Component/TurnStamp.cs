using SSMP.Networking.Packet;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>(coop, 0.7 hits) One component's TurnOrder stamps: the epoch and count it sends as scene host, and the
/// last it applied as a copy.</summary>
internal sealed class TurnStamp {
    private uint _epoch;
    private ushort _count;
    private uint _lastEpoch;
    private int _last = -1;

    /// <summary>This game became the scene host in <paramref name="epoch"/>.</summary>
    public void Hosts(uint epoch) => _epoch = epoch;

    /// <summary>The next stamp this game sends.</summary>
    public (uint Epoch, ushort Number) Next() => (_epoch, ++_count);

    /// <summary>Writes a stamp first in an update.</summary>
    public static void Write(IPacket packet, (uint Epoch, ushort Number) stamp) {
        packet.Write(stamp.Epoch);
        packet.Write(stamp.Number);
    }

    /// <summary>The bytes a stamp takes.</summary>
    public const int Size = 6;

    /// <summary>Reads an update's stamp: true and kept as the last when it is applied, false for a resend overtaken.
    /// </summary>
    public bool Takes(IPacket packet) => Takes(packet.ReadUInt(), packet.ReadUShort());

    /// <summary>Whether a state with this stamp is applied, kept as the last when it is. With
    /// <paramref name="again"/> the last one itself is taken again (an entity's update that waits a frame with its
    /// death comes through twice).</summary>
    public bool Takes(uint epoch, ushort number, bool again = false) {
        if (again && epoch == _lastEpoch && number == _last) return true;
        if (!TurnOrder.Applies(epoch, number, _lastEpoch, _last)) return false;
        _lastEpoch = epoch;
        _last = number;
        return true;
    }

    /// <summary>The server's snapshot: whether the incoming stamp is older than the kept one.</summary>
    public static bool Older(IPacket incoming, IPacket kept) {
        var (e, n) = (incoming.ReadUInt(), incoming.ReadUShort());
        return !TurnOrder.Applies(e, n, kept.ReadUInt(), kept.ReadUShort());
    }
}
