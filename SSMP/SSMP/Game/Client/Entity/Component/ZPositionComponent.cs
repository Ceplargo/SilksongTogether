using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the Z-position of an entity.
internal class ZPositionComponent : EntityComponent {
    /// <summary>
    /// The last value of the Z position.
    /// </summary>
    private float _lastZ;

    /// <summary>
    /// (coop, 0.7 looks) When this game, as scene host, last sent the depth (unscaled time; CopyDepth.Sends).
    /// </summary>
    private float _sentAt = float.NegativeInfinity;

    /// <summary>
    /// (coop, 0.7 looks) Whether the enemy registry asks for this enemy's depth (the Fourth Chorus): sent again each
    /// second too (CopyDepth.Sends). Any other's is sent on a change and once more (CopyDepth.SendsSettling).
    /// </summary>
    private readonly bool _eachSecond;

    /// <summary>(coop, 0.7 looks) Whether the last depth was sent its second time (CopyDepth.SendsSettling).</summary>
    private bool _settled;

    /// <summary>
    /// (coop, 0.7 looks) The host's last depth word in this game, if one came (CopyDepth).
    /// </summary>
    public float? Told { get; private set; }

    /// <summary>(coop, 0.7.1 sounds B, NOTES 2884) The scene host's number on each depth sent, and the last this copy
    /// took: one lost and sent again after newer ones is dropped (TurnOrder).</summary>
    private readonly TurnStamp _stamp = new();

    /// <summary>(coop, 0.7.1 sounds B) The last depth sent: stale_turn's forced loss sends it again after the next
    /// (TurnOrder.SendsInOrder).</summary>
    private ((uint, ushort) Stamp, float Depth)? _lastSent;

    public ZPositionComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        bool eachSecond = true
    ) : base(netClient, entityId, gameObject) {
        _lastZ = gameObject.Host != null ? gameObject.Host.transform.position.z : 0f;
        _eachSecond = eachSecond;
        _settled = CopyDepth.StartsSettled(HasOwnDepth(gameObject.Host));
    }

    /// <summary>
    /// Callback for checking the Z-position each update.
    /// </summary>
    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled) {
            return;
        }

        if (GameObject.Host == null) {
            return;
        }

        var newZ = GameObject.Host.transform.position.z;
        var sinceSent = Time.unscaledTime - _sentAt;
        if (_eachSecond ? CopyDepth.Sends(!_lastZ.Equals(newZ), sinceSent)
                : CopyDepth.SendsSettling(CopyDepth.Moved(_lastZ, newZ), sinceSent, ref _settled)) {
            _lastZ = newZ;
            _sentAt = Time.unscaledTime;

            var stamp = _stamp.Next();
            Send(stamp, newZ);
            if (!TurnOrder.SendsInOrder() && _lastSent is { } last) {
                Send(last.Stamp, last.Depth);
            }

            _lastSent = (stamp, newZ);
        }
    }

    /// <summary>One depth, with its number.</summary>
    private void Send((uint, ushort) stamp, float depth) {
        var data = new EntityNetworkData {
            Type = EntityComponentType.ZPosition
        };
        TurnStamp.Write(data.Packet, stamp);
        data.Packet.Write(depth);

        SendData(data);
    }

    /// <inheritdoc />
    public override void InitializeHost(uint sceneHostEpoch) {
        _stamp.Hosts(sceneHostEpoch);
        base.InitializeHost(sceneHostEpoch);
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
        // (coop, 0.7 looks) taken over: the depth the players saw stays. The original's own SetZ, held until now, would
        // pick another one half a second on, and bring an enemy still in the background to the front
        if (Told is not { } z || GameObject.Host == null || !CopyDepth.KeepsDepth()) return;
        if (GameObject.Host.TryGetComponent<SetZ>(out var setZ)) setZ.enabled = false;
        if (GameObject.Host.TryGetComponent<SetZRandom>(out var random)) random.enabled = false;
        var position = GameObject.Host.transform.position;
        GameObject.Host.transform.position = new Vector3(position.x, position.y, z);
    }

    /// <summary>(coop, 0.7 looks) Whether the game itself gives this object a depth of its own.</summary>
    internal static bool HasOwnDepth(GameObject? gameObject) =>
        gameObject != null && (gameObject.GetComponent<SetZ>() != null || gameObject.GetComponent<SetZRandom>() != null);

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled) {
            return;
        }

        var takes = _stamp.Takes(data.Packet);
        var newZ = data.Packet.ReadFloat();
        if (!takes) {
            return;  // a resent older depth, overtaken
        }

        SetZ(GameObject.Host);
        SetZ(GameObject.Client);
        // (coop, 0.7 looks) the smoother writes the copy's place every frame from its last update: told the new depth
        // too, or a boss standing still (no place update comes) is put back at that update's depth (CopyDepth)
        if (CopyDepth.FollowsTold()) {
            Told = newZ;
            if (GameObject.Client != null &&
                GameObject.Client.TryGetComponent<SSMP.Fsm.PredictiveInterpolation>(out var smoother)) {
                smoother.SetDepth(newZ);
            }
        }

        return;

        void SetZ(GameObject gameObject) {
            if (gameObject == null) {
                return;
            }
            var position = gameObject.transform.position;
            gameObject.transform.position = new Vector3(
                position.x,
                position.y,
                newZ
            );
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
    }
}
