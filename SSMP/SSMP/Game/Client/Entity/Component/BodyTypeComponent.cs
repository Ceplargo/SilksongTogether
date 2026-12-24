using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// (coop, 0.7 sounds A, NOTES 2097) This component keeps an enemy's body type for a take-over. The scene host's game sends
/// its enemy's body type, and its gravityScale (NOTES 2153), at first and as either changes; the other games keep it (one that comes into the
/// room later gets the last from the server) and never apply it, as their copy stays kinematic
/// (EntityFsmActions' CopiesStayKinematic); a game that takes the room over gives it to the original
/// (<see cref="TakeoverBodies.BodyAtTakeover"/>, read by Entity.MakeHost's SetBody). The Conchflies' Driller A is
/// kinematic from its last Drill In to its next Emerge 2: made dynamic at a take-over, the walls it sat against pushed it
/// onto a ledge, and its dive never reached the drill floor.
/// shortcut: no stamp orders the values, as for LayerComponent: an old value resent after a newer one would be kept;
/// stamp it as TurnStamp does if a body type is ever seen out of order.
internal class BodyTypeComponent : EntityComponent {
    /// <summary>
    /// Scene host: the body type last sent, null before the first.
    /// </summary>
    private TakeoverBodies.BodyKind? _sent;

    /// <summary>
    /// Scene host: the gravityScale last sent.
    /// </summary>
    private float _sentGravity;

    /// <summary>
    /// Scene host: when it last sent (Time.unscaledTime).
    /// </summary>
    private float _sentAt;

    /// <summary>
    /// Other games: the scene host's gravityScale for the enemy (NOTES 2153), sent with the body type; null until one came.
    /// </summary>
    public float? LeadGravity { get; private set; }

    /// <summary>
    /// Other games: the scene host's body type for the enemy, kept for a take-over; null until one came.
    /// </summary>
    public TakeoverBodies.BodyKind? LeadBody { get; private set; }

    public BodyTypeComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject
    ) : base(netClient, entityId, gameObject) {
    }

    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled || GameObject.Host == null ||
            !GameObject.Host.TryGetComponent<Rigidbody2D>(out var body)) {
            return;
        }

        // (NOTES 2175) a body type at once, a gravity change at most every GravitySendGapS (TakeoverBodies.BodyToSend)
        if (TakeoverBodies.BodyToSend((TakeoverBodies.BodyKind) body.bodyType, body.gravityScale, _sent, _sentGravity,
                Time.unscaledTime - _sentAt, LeaveWindow.Leaving) is not { } send) return;
        var (kind, gravity) = send;
        _sent = kind;
        _sentGravity = gravity;
        _sentAt = Time.unscaledTime;
        var data = new EntityNetworkData {
            Type = EntityComponentType.BodyType
        };
        data.Packet.Write((byte) kind);
        data.Packet.Write(gravity);

        SendData(data);
        // (print only, 0.7 sounds A, NOTES 2099) each send, for the 19-row pass's count per row and busiest second
        Logger.Info($"(coop print) body type sent {GameObject.Host.name}: {kind} g{gravity}");
    }

    /// <inheritdoc />
    public override void InitializeHost(uint sceneHostEpoch) {
        // read by SetBody before this runs (MakeHost initializes its components last); this game sends from now on
        LeadBody = null;
        LeadGravity = null;
        _sent = null;
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled) {
            return;
        }

        LeadBody = (TakeoverBodies.BodyKind) data.Packet.ReadByte();
        LeadGravity = data.Packet.ReadFloat();
        // (print only, 0.7 sounds A, NOTES 2181) a game entering the room takes the server's stored value
        if (alreadyInSceneUpdate) {
            Logger.Info($"(coop print) body type from the room's stored data {GameObject.Host?.name}: " +
                        $"{LeadBody} g{LeadGravity}");
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
    }
}
