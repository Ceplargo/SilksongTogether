using System;
using System.Collections.Generic;
using SSMP.Animation;
using SSMP.Game;
using SSMP.Game.Client.Entity;
using SSMP.Game.Settings;
using SSMP.Internals;
using SSMP.Math;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using SSMP.Util;

namespace SSMP.Networking.Client;

/// <summary>
/// Specialization of <see cref="UpdateManager{TOutgoing,TPacketId}"/> for client to server packet sending.
/// </summary>
internal class ClientUpdateManager : UpdateManager<ServerUpdatePacket, ServerUpdatePacketId> {
    /// <summary>
    /// The outgoing packet currently indexed by <see cref="_entityUpdatesById"/>.
    /// </summary>
    private ServerUpdatePacket? _entityUpdateIndexPacket;

    /// <summary>
    /// Entity updates in the indexed packet, keyed by packet and entity identifiers.
    /// </summary>
    private readonly Dictionary<(ServerUpdatePacketId PacketId, ushort EntityId), BaseEntityUpdate>
        _entityUpdatesById = new();

    /// <summary>(coop, 0.7.1) Which entity call an <see cref="EntitySend"/> holds.</summary>
    private enum SendKind : byte {
        Spawn,
        Position,
        Scale,
        Animation,
        Active,
        Data,
        HostFsm
    }

    /// <summary>(coop, 0.7.1) One entity call, gathered for the frame's end (FrameSends).</summary>
    private struct EntitySend {
        public SendKind Kind;
        public ushort Id;
        public Vector2 Position;
        public EntityUpdate.ScaleData? Scale;
        public bool IsActive;
        public (uint Epoch, ushort Number) Stamp;
        public EntityNetworkData? Data;
        public byte FsmIndex;
        public EntityHostFsmData? Fsm;
        public AnimationRepeats.Clip Clip;
        public EntityType Spawning;
        public EntityType Spawned;
    }

    /// <summary>(coop, 0.7.1) This game's entity calls, gathered on its own thread until the frame's end.</summary>
    private FrameSends<EntitySend> Sends { get; }

    public ClientUpdateManager() {
        Sends = new FrameSends<EntitySend>(Lock, Apply);
        MonoBehaviourUtil.OnFrameEnd += FlushFrame;
    }

    /// <summary>(coop, 0.7.1) The frame's entity data, into the current packet at once (MonoBehaviourUtil.OnFrameEnd).
    /// </summary>
    public void FlushFrame() => Sends.Flush();

    /// <inheritdoc />
    protected override void OnReset() {
        Sends.Clear();
        _moveRepeats.Clear();
        _latestSettings.Clear();
    }

    private void Apply(EntitySend send) {
        switch (send.Kind) {
            case SendKind.Spawn:
                ApplyEntitySpawn(send.Id, send.Spawning, send.Spawned);
                break;
            case SendKind.Position:
                ApplyEntityPosition(send.Id, send.Position);
                break;
            case SendKind.Scale:
                // a copy: a received update's (the relay's) and a sent one's go back to their pools
                _scaleRepeats.Note(send.Id, send.Scale!.Copy());  // written at the send (BeforeSend)
                break;
            case SendKind.Animation:
                _animationRepeats.Note(send.Clip);
                break;
            case SendKind.Active:
                ApplyEntityIsActive(send.Id, send.IsActive, send.Stamp);
                break;
            case SendKind.Data:
                ApplyEntityData(send.Id, send.Data!);
                break;
            case SendKind.HostFsm:
                ApplyEntityHostFsmData(send.Id, send.FsmIndex, send.Fsm!);
                ObjectPool<EntityHostFsmData>.Return(send.Fsm!);
                break;
        }
    }

    /// <summary>(coop, 0.7.3) This player's settings as last sent, under 0.</summary>
    private readonly LatestSettings<ushort> _latestSettings = new();

    /// <inheritdoc />
    public override void ResendReliableData(ServerUpdatePacket lostPacket) {
        // Transports with built-in reliability (e.g., Steam P2P) don't need app-level resending
        if (!RequiresReliability) {
            return;
        }

        lock (Lock) {
            if (lostPacket.TryGetSendingPacketData(ServerUpdatePacketId.PlayerSetting, out var setting)) {
                var again = _latestSettings.Again(0, ((ServerPlayerSettingUpdate) setting).UpdateTypes);
                AddPlayerSettingUpdate(again.Team, again.Skin, again.Crest, again.Targetable);
            }

            CurrentUpdatePacket.SetLostReliableData(lostPacket, Arrived, OldThrows);
        }
    }

    /// <summary>
    /// Find an existing or create a new PlayerUpdate instance in the current update packet.
    /// </summary>
    /// <returns>The existing or new PlayerUpdate instance.</returns>
    private PlayerUpdate FindOrCreatePlayerUpdate() {
        if (!CurrentUpdatePacket.TryGetSendingPacketData(
                ServerUpdatePacketId.PlayerUpdate,
                out var packetData
            )) {
            packetData = new PlayerUpdate();
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.PlayerUpdate, packetData);
        }

        return (PlayerUpdate) packetData;
    }

    /// <summary>
    /// Get or create a packet data collection for the specified packet ID.
    /// </summary>
    private PacketDataCollection<T> GetOrCreateCollection<T>(ServerUpdatePacketId packetId)
        where T : IPacketData, new() {
        if (CurrentUpdatePacket.TryGetSendingPacketData(packetId, out var packetData)) {
            return (PacketDataCollection<T>) packetData;
        }

        var collection = new PacketDataCollection<T>();
        CurrentUpdatePacket.SetSendingPacketData(packetId, collection);
        return collection;
    }

    /// <summary>
    /// Send a slice packet immediately, bypassing the gameplay tick loop.
    /// </summary>
    /// <param name="chunkId">The ID of the chunk the slice belongs to.</param>
    /// <param name="sliceId">The ID of the slice within the chunk.</param>
    /// <param name="numSlices">The number of slices in the chunk.</param>
    /// <param name="data">The raw data in the slice as a byte array.</param>
    public void SetSliceData(byte chunkId, ushort sliceId, ushort numSlices, byte[] data) {
        var slicePacket = new ServerUpdatePacket();
        slicePacket.SetSendingPacketData(ServerUpdatePacketId.Slice, new SliceData {
            ChunkId = chunkId,
            SliceId = sliceId,
            NumSlices = numSlices,
            Data = data
        });
        SendSlicePacket(slicePacket);
    }

    /// <summary>
    /// Set slice acknowledgement data in the current packet.
    /// </summary>
    /// <param name="chunkId">The ID of the chunk the slice belongs to.</param>
    /// <param name="numSlices">The number of slices in the chunk.</param>
    /// <param name="acked">A boolean array containing whether a certain slice in the chunk was acknowledged.</param>
    public void SetSliceAckData(byte chunkId, ushort numSlices, bool[] acked) {
        var sliceAckData = new SliceAckData {
            ChunkId = chunkId,
            NumSlices = numSlices,
            Acked = acked
        };

        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.SliceAck, sliceAckData);
        }
    }

    /// <summary>
    /// Update the player position in the current packet.
    /// </summary>
    /// <param name="position">Vector2 representing the new position.</param>
    public void UpdatePlayerPosition(Vector2 position) {
        lock (Lock) {
            var playerUpdate = FindOrCreatePlayerUpdate();
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.Position);
            playerUpdate.Position = position;
        }
    }

    /// <summary>
    /// Update the player scale in the current packet.
    /// </summary>
    /// <param name="scale">The boolean scale.</param>
    public void UpdatePlayerScale(bool scale) {
        lock (Lock) {
            var playerUpdate = FindOrCreatePlayerUpdate();
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.Scale);
            playerUpdate.Scale = scale;
        }
    }

    /// <summary>
    /// Update the player map position in the current packet.
    /// </summary>
    /// <param name="mapPosition">Vector2 representing the new map position.</param>
    public void UpdatePlayerMapPosition(Vector2 mapPosition) {
        lock (Lock) {
            var playerUpdate = FindOrCreatePlayerUpdate();
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.MapPosition);
            playerUpdate.MapPosition = mapPosition;
        }
    }

    /// <summary>
    /// Update whether the player has a map icon.
    /// </summary>
    /// <param name="hasIcon">Whether the player has a map icon.</param>
    public void UpdatePlayerMapIcon(bool hasIcon) {
        lock (Lock) {
            if (!CurrentUpdatePacket.TryGetSendingPacketData(
                    ServerUpdatePacketId.PlayerMapUpdate,
                    out var packetData
                )) {
                packetData = new PlayerMapUpdate();
                CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.PlayerMapUpdate, packetData);
            }

            ((PlayerMapUpdate) packetData).HasIcon = hasIcon;
        }
    }

    /// <summary>
    /// Update the player animation in the current packet.
    /// </summary>
    /// <param name="clip">The animation clip.</param>
    /// <param name="frame">The frame of the animation.</param>
    /// <param name="effectInfo">Byte array of effect info.</param>
    public void UpdatePlayerAnimation(AnimationClip clip, int frame = 0, byte[]? effectInfo = null) {
        lock (Lock) {
            // written at the send (BeforeSend), in this one and the next two
            _moveRepeats.Note(0, new AnimationInfo {
                ClipId = (ushort) clip,
                Frame = (byte) frame,
                EffectInfo = effectInfo,
                Number = ++_moveNumber
            });
        }
    }

    /// <summary>(coop, 0.7.3) Each of this player's moves in this send and its next ones (MoveRepeats).</summary>
    private readonly MoveRepeats _moveRepeats = new();

    /// <summary>(coop, 0.7.3) The number of this player's last move.</summary>
    private ushort _moveNumber;

    /// <summary>
    /// Set entity spawn data for an entity that spawned later in the scene.
    /// </summary>
    /// <param name="id">The ID of the entity.</param>
    /// <param name="spawningType">The type of the entity that spawned the new entity.</param>
    /// <param name="spawnedType">The type of the entity that was spawned.</param>
    public void SetEntitySpawn(ushort id, EntityType spawningType, EntityType spawnedType) =>
        Sends.Add(new EntitySend { Kind = SendKind.Spawn, Id = id, Spawning = spawningType, Spawned = spawnedType },
            MonoBehaviourUtil.GathersFrame);

    private void ApplyEntitySpawn(ushort id, EntityType spawningType, EntityType spawnedType) {
        lock (Lock) {
            var entitySpawnCollection = GetOrCreateCollection<EntitySpawn>(ServerUpdatePacketId.EntitySpawn);
            entitySpawnCollection.DataInstances.Add(
                new EntitySpawn {
                    Id = id,
                    SpawningType = spawningType,
                    SpawnedType = spawnedType
                }
            );
        }
    }

    /// <summary>
    /// Find an existing or create a new EntityUpdate instance in the current update packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="packetId">The packet ID for the entity update type.</param>
    /// <typeparam name="T">The type of the entity update. Either <see cref="EntityUpdate"/> or
    /// <see cref="ReliableEntityUpdate"/>.</typeparam>
    /// <returns>The existing or new EntityUpdate instance.</returns>
    private T FindOrCreateEntityUpdate<T>(ushort entityId, ServerUpdatePacketId packetId)
        where T : BaseEntityUpdate, new() {
        // Start a fresh index per packet.
        if (!ReferenceEquals(_entityUpdateIndexPacket, CurrentUpdatePacket)) {
            _entityUpdateIndexPacket = CurrentUpdatePacket;
            _entityUpdatesById.Clear();
        }

        var key = (packetId, entityId);
        // Reuse the update already queued.
        if (_entityUpdatesById.TryGetValue(key, out var existingUpdate)) {
            return (T) existingUpdate;
        }

        var entityUpdateCollection = GetOrCreateCollection<T>(packetId);

        // Create new entity update
        var entityUpdate = new T { Id = entityId };
        entityUpdateCollection.DataInstances.Add(entityUpdate);
        // Index the newly queued update.
        _entityUpdatesById.Add(key, entityUpdate);
        return entityUpdate;
    }

    /// <summary>
    /// Update an entity's position in the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="position">The new position of the entity.</param>
    public void UpdateEntityPosition(ushort entityId, Vector2 position) =>
        Sends.Add(new EntitySend { Kind = SendKind.Position, Id = entityId, Position = position },
            MonoBehaviourUtil.GathersFrame);

    private void ApplyEntityPosition(ushort entityId, Vector2 position) {
        lock (Lock) {
            var entityUpdate = FindOrCreateEntityUpdate<EntityUpdate>(entityId, ServerUpdatePacketId.EntityUpdate);
            entityUpdate.UpdateTypes.Add(EntityUpdateType.Position);
            entityUpdate.Position = position;
        }
    }

    /// <summary>
    /// Update an entity's scale in the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="scale">The scale data of the entity.</param>
    public void UpdateEntityScale(ushort entityId, EntityUpdate.ScaleData scale) =>
        Sends.Add(new EntitySend { Kind = SendKind.Scale, Id = entityId, Scale = scale }, MonoBehaviourUtil.GathersFrame);

    private void ApplyEntityScale(ushort entityId, EntityUpdate.ScaleData scale) {
        lock (Lock) {
            var entityUpdate = FindOrCreateEntityUpdate<EntityUpdate>(entityId, ServerUpdatePacketId.EntityUpdate);
            entityUpdate.UpdateTypes.Add(EntityUpdateType.Scale);
            entityUpdate.Scale = scale;
        }
    }

    /// <summary>
    /// Update an entity's animation ID in the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="animationId">The new animation ID of the entity.</param>
    /// <param name="animationWrapMode">The wrap mode of the animation of the entity.</param>
    public void UpdateEntityAnimation(ushort entityId, byte animationId, byte animationWrapMode, uint epoch,
        ushort order) => Sends.Add(new EntitySend {
        Kind = SendKind.Animation,
        Clip = new AnimationRepeats.Clip(entityId, animationId, animationWrapMode, epoch, order)
    }, MonoBehaviourUtil.GathersFrame);

    /// <summary>(coop, 0.7) Each body's clip in this send and its next ones, with its number (AnimationRepeats).</summary>
    private readonly AnimationRepeats _animationRepeats = new();

    /// <summary>(coop, 0.7.1) Each body's facing in this send, and a turn in its next ones too (TurnRepeats).</summary>
    private readonly TurnRepeats<EntityUpdate.ScaleData> _scaleRepeats = new(EntityUpdate.ScaleData.Same);

    /// <inheritdoc />
    protected override void BeforeSend() {
        foreach (var (_, move) in _moveRepeats.Due(MoveRepeats.NowMs)) {
            var playerUpdate = FindOrCreatePlayerUpdate();
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.Animation);
            playerUpdate.AnimationInfos.Add(move);
        }

        foreach (var (id, scale) in _scaleRepeats.Due()) ApplyEntityScale(id, scale.Copy());

        foreach (var clip in _animationRepeats.Due()) {
            var entityUpdate = FindOrCreateEntityUpdate<EntityUpdate>(clip.Id, ServerUpdatePacketId.EntityUpdate);
            entityUpdate!.UpdateTypes.Add(EntityUpdateType.Animation);
            entityUpdate.AnimationId = clip.AnimationId;
            entityUpdate.AnimationWrapMode = clip.WrapMode;
            entityUpdate.AnimationEpoch = clip.Epoch;
            entityUpdate.AnimationOrder = clip.Order;
        }
    }

    /// <summary>
    /// Update whether an entity is active or not.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="isActive">Whether the entity is active or not.</param>
    /// <param name="stamp">(coop, 0.7 looks) Its scene host epoch and number (TurnOrder).</param>
    public void UpdateEntityIsActive(ushort entityId, bool isActive, (uint Epoch, ushort Number) stamp) =>
        Sends.Add(new EntitySend { Kind = SendKind.Active, Id = entityId, IsActive = isActive, Stamp = stamp },
            MonoBehaviourUtil.GathersFrame);

    private void ApplyEntityIsActive(ushort entityId, bool isActive, (uint Epoch, ushort Number) stamp) {
        lock (Lock) {
            var entityUpdate =
                FindOrCreateEntityUpdate<ReliableEntityUpdate>(entityId, ServerUpdatePacketId.ReliableEntityUpdate);
            entityUpdate.UpdateTypes.Add(EntityUpdateType.Active);
            entityUpdate.IsActive = isActive;
            entityUpdate.ActiveEpoch = stamp.Epoch;
            entityUpdate.ActiveNumber = stamp.Number;
        }
    }

    /// <summary>
    /// Add data to an entity's update in the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="data">The entity network data to add.</param>
    public void AddEntityData(ushort entityId, EntityNetworkData data) =>
        Sends.Add(new EntitySend { Kind = SendKind.Data, Id = entityId, Data = data }, MonoBehaviourUtil.GathersFrame);

    private void ApplyEntityData(ushort entityId, EntityNetworkData data) {
        lock (Lock) {
            var entityUpdate =
                FindOrCreateEntityUpdate<ReliableEntityUpdate>(entityId, ServerUpdatePacketId.ReliableEntityUpdate);
            entityUpdate.UpdateTypes.Add(EntityUpdateType.Data);
            entityUpdate.GenericData.Add(data);
        }
    }

    /// <summary>
    /// Add host entity FSM data to the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="fsmIndex">The index of the FSM of the entity.</param>
    /// <param name="data">The host FSM data to add.</param>
    public void AddEntityHostFsmData(ushort entityId, byte fsmIndex, EntityHostFsmData data) {
        // a copy of it as it is now: the caller's may change before the frame's end
        var copy = ObjectPool<EntityHostFsmData>.Get();
        copy.MergeData(data);
        Sends.Add(new EntitySend { Kind = SendKind.HostFsm, Id = entityId, FsmIndex = fsmIndex, Fsm = copy },
            MonoBehaviourUtil.GathersFrame);
    }

    private void ApplyEntityHostFsmData(ushort entityId, byte fsmIndex, EntityHostFsmData data) {
        lock (Lock) {
            var entityUpdate =
                FindOrCreateEntityUpdate<ReliableEntityUpdate>(entityId, ServerUpdatePacketId.ReliableEntityUpdate);
            entityUpdate.UpdateTypes.Add(EntityUpdateType.HostFsm);

            if (entityUpdate.HostFsmData.TryGetValue(fsmIndex, out var existingData)) {
                existingData.MergeData(data);
            } else {
                var pooledData = ObjectPool<EntityHostFsmData>.Get();
                pooledData.MergeData(data);
                entityUpdate.HostFsmData.Add(fsmIndex, pooledData);
            }
        }
    }

    /// <summary>
    /// Set that the player has disconnected in the current packet.
    /// </summary>
    public void SetPlayerDisconnect() {
        Sends.Flush();
        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.PlayerDisconnect, new EmptyData());
        }
    }

    /// <summary>
    /// Set enter scene data in the current packet.
    /// </summary>
    /// <param name="sceneName">The name of the entered scene.</param>
    /// <param name="position">The position of the player.</param>
    /// <param name="scale">The scale of the player.</param>
    /// <param name="animationClipId">The animation clip ID of the player.</param>
    public void SetEnterSceneData(
        string sceneName,
        Vector2 position,
        bool scale,
        ushort animationClipId
    ) {
        var enterSceneData = new ServerPlayerEnterScene {
            NewSceneName = sceneName,
            Position = position,
            Scale = scale,
            AnimationClipId = animationClipId
        };

        Sends.Flush();
        lock (Lock) {
            _animationRepeats.Clear();
            _scaleRepeats.Clear();
            _moveRepeats.EndRepeats();
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.PlayerEnterScene, enterSceneData);
        }
    }

    /// <summary>
    /// Set that the player has left the given scene in the current packet.
    /// </summary>
    /// <param name="sceneName">The name of the scene that the player left.</param>
    public void SetLeftScene(string sceneName) {
        var leaveSceneData = new ServerPlayerLeaveScene { SceneName = sceneName };

        Sends.Flush();
        lock (Lock) {
            _animationRepeats.Clear();
            _scaleRepeats.Clear();
            _moveRepeats.EndRepeats();
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.PlayerLeaveScene, leaveSceneData);
        }
    }

    /// <summary>
    /// Set that the player has died in the current packet.
    /// </summary>
    public void SetDeath() {
        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.PlayerDeath, new ReliableEmptyData());
        }
    }

    /// <summary>
    /// Set a chat message in the current packet.
    /// </summary>
    /// <param name="message">The string message.</param>
    public void SetChatMessage(string message) {
        var chatMessage = new ChatMessage { Message = message };

        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.ChatMessage, chatMessage);
        }
    }

    /// <summary>(0.7.1 hits) Everything set in the action goes out in the same update: the send thread waits for it.</summary>
    public void InOneUpdate(Action set) {
        lock (Lock) {
            set();
        }
    }

    /// <summary>
    /// Set save update data.
    /// </summary>
    /// <param name="index">The index of the save data entry.</param>
    /// <param name="value">The array of bytes that represents the changed value.</param>
    /// <param name="number">This game's number for the update, so the server applies it once.</param>
    /// <param name="claim">(coop) The one-of-a-kind action the update belongs to, or "" (decision "The lock").</param>
    public void SetSaveUpdate(ushort index, byte[] value, ulong number, string claim = "") {
        lock (Lock) {
            var saveUpdateCollection = GetOrCreateCollection<SaveUpdate>(ServerUpdatePacketId.SaveUpdate);
            saveUpdateCollection.DataInstances.Add(
                new SaveUpdate {
                    SaveDataIndex = index,
                    Value = value,
                    Number = number,
                    Claim = claim
                }
            );
        }
    }

    /// <summary>
    /// Set server settings update.
    /// </summary>
    /// <param name="serverSettings">The server settings instance that contains the updated values.</param>
    public void SetServerSettingsUpdate(ServerSettings serverSettings) {
        var settingsUpdate = new ServerSettingsUpdate { ServerSettings = serverSettings };

        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.ServerSettings, settingsUpdate);
        }
    }

    /// <summary>
    /// Add a player setting update to the current packet.
    /// </summary>
    /// <param name="team">The team that the player would like to switch to, or null, if the team does not need to be
    /// updated.</param>
    /// <param name="skinId">The ID of the skin that the player would like to switch to, or null, if the skin does not
    /// need to be updated.</param>
    /// <param name="crestType">The type of crest that the player has switched to.</param>
    /// <param name="targetable">Whether enemies may target the player, or null, if that did not change.</param>
    public void AddPlayerSettingUpdate(
        Team? team = null,
        byte? skinId = null,
        CrestType? crestType = null,
        bool? targetable = null
    ) {
        if (!team.HasValue && !skinId.HasValue && !crestType.HasValue && !targetable.HasValue) {
            return;
        }

        lock (Lock) {
            _latestSettings.Note(0, new(team, skinId, crestType, targetable));
            if (!CurrentUpdatePacket.TryGetSendingPacketData(
                    ServerUpdatePacketId.PlayerSetting,
                    out var packetData
                )) {
                packetData = new ServerPlayerSettingUpdate();
                CurrentUpdatePacket.SetSendingPacketData(ServerUpdatePacketId.PlayerSetting, packetData);
            }

            var playerSettingUpdate = (ServerPlayerSettingUpdate) packetData;

            if (team.HasValue) {
                playerSettingUpdate.UpdateTypes.Add(PlayerSettingUpdateType.Team);
                playerSettingUpdate.Team = team.Value;
            }

            if (skinId.HasValue) {
                playerSettingUpdate.UpdateTypes.Add(PlayerSettingUpdateType.Skin);
                playerSettingUpdate.SkinId = skinId.Value;
            }

            if (crestType.HasValue) {
                playerSettingUpdate.UpdateTypes.Add(PlayerSettingUpdateType.Crest);
                playerSettingUpdate.CrestType = crestType.Value;
            }

            if (targetable.HasValue) {
                playerSettingUpdate.UpdateTypes.Add(PlayerSettingUpdateType.Targetable);
                playerSettingUpdate.Targetable = targetable.Value;
            }
        }
    }
}
