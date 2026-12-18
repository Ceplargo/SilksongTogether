using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the rotation of the entity.
internal class RotationComponent : EntityComponent {
    /// <summary>
    /// The last rotation of the entity.
    /// </summary>
    private Vector3 _lastRotation;

    /// <summary>(coop, 0.7 hits) The scene host's count of its sent turns, and the last one this copy applied (-1 for
    /// none): a resent older turn is dropped (TurnOrder).</summary>
    private readonly TurnStamp _stamp = new();

    /// <summary>(coop, 0.7 hits) The last turn sent: stale_turn's forced loss sends it again after the next
    /// (TurnOrder.SendsInOrder).</summary>
    private ((uint, ushort) Stamp, float Angle)? _lastSent;

    public RotationComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject
    ) : base(netClient, entityId, gameObject) {
    }

    /// <summary>
    /// Callback method to check for rotation updates.
    /// </summary>
    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled) {
            return;
        }

        if (GameObject.Host == null) {
            return;
        }

        var transform = GameObject.Host.transform;

        var newRotation = transform.rotation.eulerAngles;
        if (newRotation != _lastRotation) {
            _lastRotation = newRotation;
            var stamp = _stamp.Next();
            Send(stamp, newRotation.z);
            if (!TurnOrder.SendsInOrder() && _lastSent is { } last) {
                Send(last.Stamp, last.Angle);
            }

            _lastSent = (stamp, newRotation.z);
        }
    }

    /// <summary>One turn, with its number.</summary>
    private void Send((uint, ushort) stamp, float angle) {
        var data = new EntityNetworkData {
            Type = EntityComponentType.Rotation
        };
        TurnStamp.Write(data.Packet, stamp);
        data.Packet.Write(angle);

        SendData(data);
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
    }

    /// <inheritdoc />
    public override void InitializeHost(uint sceneHostEpoch) {
        _stamp.Hosts(sceneHostEpoch);
        base.InitializeHost(sceneHostEpoch);
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var takes = _stamp.Takes(data.Packet);
        var rotation = data.Packet.ReadFloat();
        if (!takes) {
            return;  // a resent older turn, overtaken
        }

        SetRotation(GameObject.Host);
        SetRotation(GameObject.Client);
        
        void SetRotation(GameObject obj) {
            if (obj == null) {
                return;
            }
            var transform = obj.transform;
            var eulerAngles = transform.eulerAngles;
            transform.eulerAngles = new Vector3(
                eulerAngles.x,
                eulerAngles.y,
                rotation
            );
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
    }
}
