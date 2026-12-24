using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// (coop, 0.7.1 hits, NOTES 2990) The Cogwork Dancers' beat. Their arena is no entity, so each game's beat ran on its own
/// timer: a hit that pauses one game alone put the other's a beat ahead, and from then on its pendulum swung the other way,
/// and a phase's music started at another moment. The scene host's game sends each beat, with the state its pendulum went
/// to, the phase its music is in, and a number its dives' voices are picked by (DanceDives.Voice); the other games beat
/// then (DanceArena.Beat), and start a phase as it has (DanceArena.Start). It carries its clock too, by which the room's
/// wheels turn (DanceWheels), and the angles its Wind Up cogs stand at (DanceWheels.Stand).
internal class DanceBeatComponent : EntityComponent {
    /// <summary>The last beat's number, sent or given: a new scene host counts on from it.</summary>
    private int _seq = -1;

    /// <summary>The arena's beat timer at the last look: it falls as the game beats.</summary>
    private float _waited;

    /// <summary>When this game last beat, by its own timer or the scene host's word (Time.time).</summary>
    private float _beatAt;

    /// <summary>The scene host's arena has started a phase that this game's has yet to.</summary>
    private bool _starts;

    /// <summary>How far the scene host's clock is ahead of this game's (Time.time); it stays as this game leads.</summary>
    private float _ahead;

    /// <summary>
    /// (coop, 0.7.1 hits, NOTES 3078) A beat resent after a lost packet came 0.1 to 0.14 s late, its clock with it, and
    /// the wheels stood that far back until the next (lag 50). Each beat says when it left by its game's real clock; the
    /// quickest one from that game is how long a beat takes, and the clock of a later one is moved on by what it lost.
    /// A freeze in the scene host's game still holds its clock back, as it holds its wheels.
    /// </summary>
    private static readonly ushort Sender = (ushort) new System.Random().Next(1, 65536);

    /// <summary>The game the last beat came from (its Sender), the quickest a beat of it took, and when one came.</summary>
    private ushort _from;

    private float _quickest, _heardAt;

    /// <summary>How fast the quickest may grow, in seconds a second, as when the network itself slows.</summary>
    private const float Slows = 0.005f;

    private VectorCurveAnimator[]? _wheels;

    private VectorCurveAnimator[]? _cogs;

    public DanceBeatComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject
    ) : base(netClient, entityId, gameObject) {
        MonoBehaviourUtil.Instance.OnLateUpdateEvent += OnLateUpdate;
    }

    private Transform? Arena => GameObject.Host != null ? GameObject.Host.transform.parent : null;

    /// <summary>After the FSMs, so a beat goes with the dancers' states of its frame.</summary>
    private void OnLateUpdate() {
        if (Arena is not { } arena || DanceArena.Waited(arena) is not { } waited) return;
        if (DanceWheels.TurnsAlike()) DanceWheels.Turn(_wheels ??= DanceWheels.Find(), Time.time + _ahead);
        if (_starts && IsControlled && DanceArena.Start(arena)) _starts = false;
        var beaten = waited < _waited;
        _waited = waited;
        if (!beaten) return;
        _beatAt = Time.time;
        if (IsControlled) return;

        // the run of dives now out keeps its number: its voices are still to come
        if (DanceArena.Seed == null || !DanceArena.Dives(arena)) DanceArena.Seed = (byte) UnityEngine.Random.Range(0, 256);
        _seq = (ushort) (_seq + 1);
        var data = new EntityNetworkData { Type = EntityComponentType.DanceBeat };
        data.Packet.Write((ushort) _seq);
        data.Packet.Write(DanceArena.Pendulum());
        data.Packet.Write(DanceArena.Music(arena));
        data.Packet.Write(DanceArena.Seed.Value);
        data.Packet.Write(Time.time + _ahead);
        data.Packet.Write(Sender);
        data.Packet.Write(Time.realtimeSinceStartup);
        var angles = DanceWheels.Angles(_cogs ??= DanceWheels.FindCogs());
        data.Packet.Write((byte) angles.Length);
        foreach (var angle in angles) data.Packet.Write(angle);
        SendData(data);
    }

    /// <inheritdoc />
    public override void InitializeHost(uint sceneHostEpoch) {
        // the next beat is a beat after the last, not the one it waited for from the room's game
        if (Arena is { } arena) DanceArena.Wait(arena, Time.time - _beatAt);
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var seq = data.Packet.ReadUShort();
        var pendulum = data.Packet.ReadByte();
        var music = data.Packet.ReadByte();
        var seed = data.Packet.ReadByte();
        var clock = data.Packet.ReadFloat();
        var from = data.Packet.ReadUShort();
        var sentAt = data.Packet.ReadFloat();
        var angles = new float[data.Packet.ReadByte()];
        for (var i = 0; i < angles.Length; i++) angles[i] = data.Packet.ReadFloat();
        if (!IsControlled || !DanceDives.KeepsBeat() || !BodyBox.Newer(_seq, seq)) return;
        _seq = seq;
        DanceArena.Seed = seed;
        // a game that has just come in gets the last beat the server kept, which is no beat of now
        if (alreadyInSceneUpdate || Arena is not { } arena) return;
        var took = Time.realtimeSinceStartup - sentAt;
        _quickest = from != _from ? took : Mathf.Min(took, _quickest + Slows * (Time.realtimeSinceStartup - _heardAt));
        (_from, _heardAt) = (from, Time.realtimeSinceStartup);
        var late = took - _quickest;
        if (late > 0.03f) Logger.Info($"(coop print) dance beat {seq} came {late:F3} s late");
        _ahead = clock + (DanceWheels.ClockHolds() ? late : 0f) - Time.time;
        if (DanceWheels.CogsAlike()) DanceWheels.Stand(_cogs ??= DanceWheels.FindCogs(), angles);
        if (!DanceArena.Beat(arena, pendulum, Time.time - _beatAt)) return;
        _beatAt = Time.time;
        _waited = float.MinValue;
        _starts = DanceArena.Starts(arena, music);
    }

    /// <inheritdoc />
    public override void Destroy() {
        MonoBehaviourUtil.Instance.OnLateUpdateEvent -= OnLateUpdate;
        DanceArena.Seed = null;
    }
}
