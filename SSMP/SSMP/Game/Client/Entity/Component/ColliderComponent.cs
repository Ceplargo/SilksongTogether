using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the <see cref="Collider2D"/> unity component of an entity.
internal class ColliderComponent : EntityComponent {
    /// <summary>
    /// Host-client pair for the box collider of the entity.
    /// </summary>
    private readonly HostClientPair<Collider2D> _collider;

    /// <summary>(coop, 0.5 enemies B) Every collider on the root, the first being <see cref="_collider"/>'s, in the same
    /// order in both objects (RootColliders).</summary>
    private readonly Collider2D[] _hostAll;
    private readonly Collider2D[] _clientAll;

    /// <summary>The root colliders' states last sent, and this frame's (kept, so a frame allocates nothing).</summary>
    private bool[]? _lastSent;
    private bool[] _now = [];

    public ColliderComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        HostClientPair<Collider2D> collider
    ) : base(netClient, entityId, gameObject) {
        _collider = collider;
        _hostAll = gameObject.Host != null ? gameObject.Host.GetComponents<Collider2D>() : [];
        _clientAll = gameObject.Client != null ? gameObject.Client.GetComponents<Collider2D>() : [];
    }

    /// <summary>
    /// Callback for checking the collider each update.
    /// </summary>
    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled) {
            return;
        }

        if (_collider.Host == null) {
            return;
        }

        var count = System.Math.Max(1, RootColliders.Kept(_hostAll.Length));
        if (_now.Length != count) _now = new bool[count];
        _now[0] = _collider.Host.enabled;
        for (var i = 1; i < count; i++) _now[i] = _hostAll[i] != null && _hostAll[i].enabled;
        if (RootColliders.Changed(_lastSent, _now)) {
            var hostName = GameObject?.Host != null ? GameObject.Host.name : "Unknown";
            Logger.Info($"Collider of {hostName} enabled changed to: {string.Join(",", _now)}");
            _lastSent = (bool[]) _now.Clone();

            var data = new EntityNetworkData {
                Type = EntityComponentType.Collider
            };
            // the first as before, then the root's other colliders (the Peaks Drifter's box that hurts heroes)
            data.Packet.Write(_now[0]);
            data.Packet.Write((byte) (count - 1));
            for (var i = 1; i < count; i++) data.Packet.Write(_now[i]);

            SendData(data);
        }
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var clientName = GameObject?.Client != null ? GameObject.Client.name : "Unknown";
        Logger.Info($"Received collider update for {clientName}");

        if (!IsControlled) {
            Logger.Info("  Entity was not controlled");
            return;
        }

        if (data.Packet.Length < 1) {
            Logger.Warn($"Received empty collider update for entity {clientName}, ignoring");
            return;
        }

        var enabled = data.Packet.ReadBool();
        if (_collider.Host != null) {
            _collider.Host.enabled = enabled;
        }

        if (_collider.Client != null) {
            _collider.Client.enabled = enabled;
        }

        var others = data.Packet.ReadByte();
        for (var i = 1; i <= others; i++) {
            var on = data.Packet.ReadBool();
            if (i < _hostAll.Length && _hostAll[i] != null) _hostAll[i].enabled = on;
            if (i < _clientAll.Length && _clientAll[i] != null) _clientAll[i].enabled = on;
        }

        Logger.Info($"  Enabled: {enabled}");
    }

    /// <inheritdoc />
    public override void Destroy() {
    }
}
