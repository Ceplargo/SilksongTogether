using System.Runtime.CompilerServices;
using SSMP.Api.Client;
using SSMP.Internals;
using SSMP.Networking;
using UnityEngine;

namespace SSMP.Game.Client;

/// <inheritdoc />
internal class ClientPlayerData : IClientPlayer {
    /// <inheritdoc />
    public required ushort Id { get; init; }

    /// <inheritdoc />
    public required string Username { get; init; }

    /// <inheritdoc />
    public bool IsInLocalScene { get; set; }

    /// <inheritdoc />
    public GameObject? PlayerContainer { get; set; }

    /// <summary>
    /// The player object of the player's copy in our scene; none once the copy went back (<see cref="ForgetCopy"/>).
    /// </summary>
    public GameObject? PlayerObject { get; set; }

    /// <summary>
    /// (coop, 0.7.4) The copy went back to be used again, maybe by another player next: this player's data no longer names
    /// it. Skipped, a player who comes back or quits takes that other player's copy off the enemies' targets.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void ForgetCopy() => PlayerObject = null;

    /// <inheritdoc />
    GameObject? IClientPlayer.PlayerObject => IsInLocalScene ? PlayerObject : null;

    /// <summary>
    /// Whether enemies may target this player. False while the player watches a boss fight.
    /// </summary>
    public bool Targetable { get; set; } = true;

    /// <inheritdoc />
    public Team Team { get; set; }

    /// <inheritdoc />
    public byte SkinId { get; set; }

    /// <summary>
    /// (coop, 0.7.3) The colour of this player's dress (<see cref="DressColours"/>).
    /// </summary>
    public byte Dress { get; init; }

    /// <inheritdoc />
    public CrestType CrestType { get; set; }

    /// <summary>
    /// (coop, 0.7.3) Which of this player's moves are still to be played here: each comes in three sends.
    /// </summary>
    public MoveOrder Moves { get; } = new();
}
