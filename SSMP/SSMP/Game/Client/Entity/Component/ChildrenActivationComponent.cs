using System.Linq;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>The Coral Judge's child objects follow their own native activation, including the first snapshot.</summary>
internal class ChildrenActivationComponent : EntityComponent {
    private readonly GameObject[] _hostChildren;
    private readonly GameObject[] _clientChildren;
    private readonly int[] _pairs;
    private byte[]? _lastActive;

    /// <summary>(coop, 0.7.1) Set by the entity: whether an off of this copy's child waits for the hold of its hurt box
    /// (DamageHeroComponent.HoldsChildOff), which then switches it off.</summary>
    internal System.Func<GameObject, bool>? HoldsOff;

    /// <summary>(coop, 0.5 enemies A) The scene host's epoch and count of snapshots sent, and the other game's last
    /// taken (ChildActivation.IsOld).</summary>
    private uint _epoch;

    private ushort _sent;
    private uint _takenEpoch;
    private int _taken = -1;

    public ChildrenActivationComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject
    ) : base(netClient, entityId, gameObject) {
        _hostChildren = gameObject.Host.GetChildren().ToArray();
        _clientChildren = gameObject.Client.GetChildren().ToArray();
        _pairs = DamagePairs.Align(_hostChildren.Select(child => child.name).ToArray(),
                                  _clientChildren.Select(child => child.name).ToArray());
    }

    public override void OnUpdate() {
        if (IsControlled || GameObject.Host == null || _hostChildren.Length == 0) {
            return;
        }

        var active = PartBits.Pack(_hostChildren.Select(child => child != null && child.activeSelf).ToArray());
        if (!ChildActivation.NeedsUpdate(_lastActive, active)) {
            return;
        }

        _lastActive = active;
        var data = new EntityNetworkData { Type = EntityComponentType.ChildrenActivation };
        data.Packet.Write(_epoch);
        data.Packet.Write(++_sent);
        data.Packet.Write((byte) active.Length);
        foreach (var part in active) {
            data.Packet.Write(part);
        }
        SendData(data);
    }

    protected override void InitializeHost() {
        _lastActive = null;
    }

    /// <summary>(coop, 0.5 enemies A) A new scene host counts from its own start, under its own epoch.</summary>
    public override void InitializeHost(uint sceneHostEpoch) {
        _epoch = sceneHostEpoch;
        _sent = 0;
        base.InitializeHost(sceneHostEpoch);
    }

    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled) {
            return;
        }

        var epoch = data.Packet.ReadUInt();
        var count = data.Packet.ReadUShort();
        if (ChildActivation.IsOld(epoch, count, _takenEpoch, _taken)) {
            ChildActivation.Dropped++;
            return;  // an older snapshot resent after a newer one
        }

        _takenEpoch = epoch;
        _taken = count;
        var active = new byte[data.Packet.ReadByte()];
        for (var i = 0; i < active.Length; i++) {
            active[i] = data.Packet.ReadByte();
        }
        for (var i = 0; i < _hostChildren.Length && PartBits.Carried(i) && i / 8 < active.Length; i++) {
            var on = PartBits.IsOn(active, i);
            if (_hostChildren[i] != null) {
                _hostChildren[i].SetActive(on);
            }
            var pair = _pairs[i];
            if (pair >= 0 && _clientChildren[pair] != null) {
                if (!on && _clientChildren[pair].activeSelf && HoldsOff?.Invoke(_clientChildren[pair]) == true) continue;
                // (coop, 0.7 hits) print only, NOTES 2040
                if (on && !_clientChildren[pair].activeSelf) TurnOnPrint.Line("ChildrenActivation take", _clientChildren[pair]);
                if (!on && _clientChildren[pair].activeSelf) TurnOnPrint.Off("ChildrenActivation take", _clientChildren[pair]);
                _clientChildren[pair].SetActive(on);
            }
        }
    }

    public override void Destroy() {
    }
}
