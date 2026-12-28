namespace SSMP.Networking.Packet.Data;

/// <summary>
/// Packet data for the player connect data.
/// </summary>
internal class PlayerConnect : GenericClientData {
    /// <summary>
    /// The username of the connecting player.
    /// </summary>
    public string Username { get; set; } = null!;

    /// <summary>
    /// (coop, 0.7.3) The colour of the connecting player's dress (<see cref="SSMP.Game.DressColours"/>).
    /// </summary>
    public byte Dress { get; set; }

    /// <summary>
    /// Construct the player connect data.
    /// </summary>
    public PlayerConnect() {
        IsReliable = true;
        DropReliableDataIfNewerExists = false;
    }

    /// <inheritdoc />
    public override void WriteData(IPacket packet) {
        packet.Write(Id);
        packet.Write(Username);
        packet.Write(Dress);
    }

    /// <inheritdoc />
    public override void ReadData(IPacket packet) {
        Id = packet.ReadUShort();
        Username = packet.ReadString();
        Dress = packet.ReadByte();
    }
}
