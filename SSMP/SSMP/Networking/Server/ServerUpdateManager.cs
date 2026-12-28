using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Game;
using SSMP.Game.Client.Entity;
using SSMP.Game.Settings;
using SSMP.Internals;
using SSMP.Math;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;

namespace SSMP.Networking.Server;

/// <summary>
/// Specialization of <see cref="UpdateManager{TOutgoing,TPacketId}"/> for server to client packet sending.
/// </summary>
internal class ServerUpdateManager : UpdateManager<ClientUpdatePacket, ClientUpdatePacketId> {
    /// <summary>
    /// The outgoing packet currently indexed by <see cref="_entityUpdatesById"/>.
    /// </summary>
    private ClientUpdatePacket? _entityUpdateIndexPacket;

    /// <summary>
    /// Entity updates in the indexed packet, keyed by packet and entity identifiers.
    /// </summary>
    private readonly Dictionary<(ClientUpdatePacketId PacketId, ushort EntityId), BaseEntityUpdate>
        _entityUpdatesById = new();

    /// <summary>(coop, 0.7.3) Each player's settings as last sent to this one, and this one's own.</summary>
    private readonly LatestSettings<(bool Self, ushort Id)> _latestSettings = new();

    /// <inheritdoc />
    public override void ResendReliableData(ClientUpdatePacket lostPacket) {
        // Transports with built-in reliability (e.g., Steam P2P) don't need app-level resending
        if (!RequiresReliability) {
            return;
        }

        lock (Lock) {
            if (lostPacket.TryGetSendingPacketData(ClientUpdatePacketId.PlayerSetting, out var settings)) {
                foreach (var data in ((PacketDataCollection<ClientPlayerSettingUpdate>) settings).DataInstances) {
                    var lost = (ClientPlayerSettingUpdate) data;
                    var again = _latestSettings.Again((lost.Self, lost.Id), lost.UpdateTypes);
                    if (lost.Self) AddPlayerSettingUpdateData(again.Team, again.Skin);
                    else AddOtherPlayerSettingUpdateData(lost.Id, again.Team, again.Skin, again.Crest, again.Targetable);
                }
            }

            CurrentUpdatePacket.SetLostReliableData(lostPacket, Arrived, OldThrows);
        }
    }

    /// <summary>
    /// Find or create a packet data instance in the current packet that matches the given ID of a client.
    /// </summary>
    /// <param name="id">The ID of the client in the generic client data.</param>
    /// <param name="packetId">The ID of the packet data.</param>
    /// <typeparam name="T">The type of the generic client packet data.</typeparam>
    /// <returns>An instance of the packet data in the packet.</returns>
    private T FindOrCreatePacketData<T>(ushort id, ClientUpdatePacketId packetId) where T : GenericClientData, new() {
        return FindOrCreatePacketData(
            packetId,
            packetData => packetData.Id == id,
            () => new T { Id = id }
        );
    }

    /// <summary>
    /// Find or create a packet data instance in the current packet that matches a function.
    /// </summary>
    /// <param name="packetId">The ID of the packet data.</param>
    /// <param name="findFunc">The function to match the packet data.</param>
    /// <param name="constructFunc">The function to construct the packet data if it does not exist.</param>
    /// <typeparam name="T">The type of the generic client packet data.</typeparam>
    /// <returns>An instance of the packet data in the packet.</returns>
    private T FindOrCreatePacketData<T>(
        ClientUpdatePacketId packetId,
        Func<T, bool> findFunc,
        Func<T> constructFunc
    ) where T : IPacketData, new() {
        PacketDataCollection<T> packetDataCollection;

        // Try to get existing collection and find matching data
        if (CurrentUpdatePacket.TryGetSendingPacketData(packetId, out var iPacketDataAsCollection)) {
            packetDataCollection = (PacketDataCollection<T>) iPacketDataAsCollection;

            // Search for existing packet data
            var dataInstances = packetDataCollection.DataInstances;
            foreach (var existingData in dataInstances.Cast<T>().Where(findFunc)) {
                return existingData;
            }
        } else {
            // Create new collection if it doesn't exist
            packetDataCollection = new PacketDataCollection<T>();
            CurrentUpdatePacket.SetSendingPacketData(packetId, packetDataCollection);
        }

        // Create and add new packet data
        var packetData = constructFunc();
        packetDataCollection.DataInstances.Add(packetData);

        return packetData;
    }

    /// <summary>
    /// Get or create a packet data collection for the specified packet ID.
    /// </summary>
    private PacketDataCollection<T> GetOrCreateCollection<T>(ClientUpdatePacketId packetId)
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
        var slicePacket = new ClientUpdatePacket();
        slicePacket.SetSendingPacketData(ClientUpdatePacketId.Slice, new SliceData {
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
            CurrentUpdatePacket.SetSendingPacketData(ClientUpdatePacketId.SliceAck, sliceAckData);
        }
    }

    /// <summary>
    /// Add player connect data to the current packet.
    /// </summary>
    /// <param name="id">The ID of the player connecting.</param>
    /// <param name="username">The username of the player connecting.</param>
    /// <param name="dress">The colour of the player's dress.</param>
    public void AddPlayerConnectData(ushort id, string username, byte dress) {
        lock (Lock) {
            var playerConnect = FindOrCreatePacketData<PlayerConnect>(id, ClientUpdatePacketId.PlayerConnect);
            playerConnect.Username = username;
            playerConnect.Dress = dress;
        }
    }

    /// <summary>
    /// Add player disconnect data to the current packet.
    /// </summary>
    /// <param name="id">The ID of the player disconnecting.</param>
    /// <param name="username">The username of the player disconnecting.</param>
    /// <param name="timedOut">Whether the player timed out or disconnected normally.</param>
    public void AddPlayerDisconnectData(ushort id, string username, bool timedOut = false) {
        lock (Lock) {
            var playerDisconnect =
                FindOrCreatePacketData<ClientPlayerDisconnect>(id, ClientUpdatePacketId.PlayerDisconnect);
            playerDisconnect.Username = username;
            playerDisconnect.TimedOut = timedOut;
        }
    }

    /// <summary>
    /// Add player enter scene data to the current packet.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="sceneName">The room the player entered.</param>
    /// <param name="position">The position of the player.</param>
    /// <param name="scale">The scale of the player.</param>
    /// <param name="animationClipId">The ID of the animation clip of the player.</param>
    public void AddPlayerEnterSceneData(
        ushort id,
        string sceneName,
        Vector2 position,
        bool scale,
        ushort animationClipId
    ) {
        lock (Lock) {
            var playerEnterScene =
                FindOrCreatePacketData<ClientPlayerEnterScene>(id, ClientUpdatePacketId.PlayerEnterScene);
            playerEnterScene.SceneName = sceneName;
            playerEnterScene.Position = position;
            playerEnterScene.Scale = scale;
            playerEnterScene.AnimationClipId = animationClipId;
        }
    }

    /// <summary>
    /// Add player already in scene data to the current packet.
    /// </summary>
    /// <param name="playerEnterSceneList">An enumerable of ClientPlayerEnterScene instances to add.</param>
    /// <param name="entitySpawnList">An enumerable of EntitySpawn instances to add.</param>
    /// <param name="entityUpdateList">An enumerable of EntityUpdate instances to add.</param>
    /// <param name="reliableEntityUpdateList">An enumerable of ReliableEntityUpdate instances to add.</param>
    /// <param name="sceneHost">Whether the player is the scene host.</param>
    /// <param name="sceneHostEpoch">The current scene host epoch.</param>
    public void AddPlayerAlreadyInSceneData(
        IEnumerable<ClientPlayerEnterScene> playerEnterSceneList,
        IEnumerable<EntitySpawn> entitySpawnList,
        IEnumerable<EntityUpdate> entityUpdateList,
        IEnumerable<ReliableEntityUpdate> reliableEntityUpdateList,
        bool sceneHost,
        uint sceneHostEpoch
    ) {
        var alreadyInScene = new ClientPlayerAlreadyInScene {
            SceneHost = sceneHost,
            SceneHostEpoch = sceneHostEpoch
        };
        alreadyInScene.PlayerEnterSceneList.AddRange(playerEnterSceneList);
        alreadyInScene.EntitySpawnList.AddRange(entitySpawnList);
        alreadyInScene.EntityUpdateList.AddRange(entityUpdateList);
        alreadyInScene.ReliableEntityUpdateList.AddRange(reliableEntityUpdateList);

        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ClientUpdatePacketId.PlayerAlreadyInScene, alreadyInScene);
        }
    }

    /// <summary>
    /// Add player leave scene data to the current packet.
    /// </summary>
    /// <param name="id">The ID of the player that left the scene.</param>
    /// <param name="sceneName">The name of the scene that the player left.</param>
    public void AddPlayerLeaveSceneData(ushort id, string sceneName) {
        lock (Lock) {
            var playerLeaveScene =
                FindOrCreatePacketData<ClientPlayerLeaveScene>(id, ClientUpdatePacketId.PlayerLeaveScene);
            playerLeaveScene.SceneName = sceneName;
        }
    }

    /// <summary>
    /// Update a player's position in the current packet.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="position">The position of the player.</param>
    public void UpdatePlayerPosition(ushort id, Vector2 position) {
        lock (Lock) {
            var playerUpdate = FindOrCreatePacketData<PlayerUpdate>(id, ClientUpdatePacketId.PlayerUpdate);
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.Position);
            playerUpdate.Position = position;
        }
    }

    /// <summary>
    /// Update a player's scale in the current packet.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="scale">The scale of the player.</param>
    public void UpdatePlayerScale(ushort id, bool scale) {
        lock (Lock) {
            var playerUpdate = FindOrCreatePacketData<PlayerUpdate>(id, ClientUpdatePacketId.PlayerUpdate);
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.Scale);
            playerUpdate.Scale = scale;
        }
    }

    /// <summary>
    /// Update a player's map position in the current packet.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="mapPosition">The map position of the player.</param>
    public void UpdatePlayerMapPosition(ushort id, Vector2 mapPosition) {
        lock (Lock) {
            var playerUpdate = FindOrCreatePacketData<PlayerUpdate>(id, ClientUpdatePacketId.PlayerUpdate);
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.MapPosition);
            playerUpdate.MapPosition = mapPosition;
        }
    }

    /// <summary>
    /// Update whether the player has a map icon.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="hasIcon">Whether the player has a map icon.</param>
    public void UpdatePlayerMapIcon(ushort id, bool hasIcon) {
        lock (Lock) {
            var playerMapUpdate = FindOrCreatePacketData<PlayerMapUpdate>(id, ClientUpdatePacketId.PlayerMapUpdate);
            playerMapUpdate.HasIcon = hasIcon;
        }
    }

    /// <summary>
    /// Update a player's animation in the current packet.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="clipId">The ID of the animation clip.</param>
    /// <param name="frame">The frame of the animation.</param>
    /// <param name="effectInfo">Byte array containing effect info.</param>
    /// <param name="number">(coop, 0.7.3) The player's number for the move (MoveRepeats).</param>
    /// <param name="age">(coop, 0.7.3) How many ms after its first send the move came to the server.</param>
    public void UpdatePlayerAnimation(ushort id, ushort clipId, byte frame, byte[]? effectInfo, ushort number, byte age) {
        lock (Lock) {
            // written at the send (BeforeSend), in this one and the next two
            _moveRepeats.Note(id, new AnimationInfo {
                ClipId = clipId,
                Frame = frame,
                EffectInfo = effectInfo,
                Number = number,
                Age = age
            });
        }
    }

    /// <summary>(coop, 0.7.3) Each other player's moves in this send and its next ones (MoveRepeats).</summary>
    private readonly MoveRepeats _moveRepeats = new();

    /// <summary>(coop, 0.7.3) Ends the repeats of the moves of a player who left this player's room.</summary>
    public void EndMoveRepeats(ushort id) {
        lock (Lock) {
            _moveRepeats.EndRepeats(id);
        }
    }

    /// <summary>
    /// Set entity spawn data for an entity that spawned.
    /// </summary>
    /// <param name="id">The ID of the entity.</param>
    /// <param name="spawningType">The type of the entity that spawned the new entity.</param>
    /// <param name="spawnedType">The type of the entity that was spawned.</param>
    public void SetEntitySpawn(ushort id, EntityType spawningType, EntityType spawnedType) =>
        Sends.Add(new EntitySend { Kind = SendKind.Spawn, Id = id, Spawning = spawningType, Spawned = spawnedType },
            FrameSends.Relaying);

    private void ApplyEntitySpawn(ushort id, EntityType spawningType, EntityType spawnedType) {
        lock (Lock) {
            var entitySpawnCollection = GetOrCreateCollection<EntitySpawn>(ClientUpdatePacketId.EntitySpawn);
            entitySpawnCollection.DataInstances.Add(
                new EntitySpawn {
                    Id = id,
                    SpawningType = spawningType,
                    SpawnedType = spawnedType
                }
            );
        }
    }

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

    /// <summary>(coop, 0.7.1) One entity call, gathered while a received packet is relayed (FrameSends).</summary>
    private struct EntitySend {
        public SendKind Kind;
        public ushort Id;
        public Vector2 Position;
        public EntityUpdate.ScaleData? Scale;
        public bool IsActive;
        public uint Epoch;
        public ushort Number;
        public List<EntityNetworkData>? Data;
        public byte FsmIndex;
        public EntityHostFsmData? Fsm;
        public AnimationRepeats.Clip Clip;
        public EntityType Spawning;
        public EntityType Spawned;
    }

    /// <summary>(coop, 0.7.1) The entity calls one received packet's relay makes to this player, gathered on the relaying
    /// thread (FrameSends.Relaying) until NetServer hands them over. Made with the manager, not at its first use: the
    /// relaying thread and a player's timeout could each make one then, and what the first held was lost.</summary>
    private FrameSends<EntitySend> Sends { get; }

    public ServerUpdateManager() => Sends = new FrameSends<EntitySend>(Lock, Apply);

    /// <summary>(coop, 0.7.1) What one received packet relayed to this player, into the current packet at once.</summary>
    public void FlushRelay() => Sends.Flush();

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
                ApplyEntityIsActive(send.Id, send.IsActive, send.Epoch, send.Number);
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

    /// <summary>
    /// Find or create an entity update instance in the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="packetId">The packet ID for the entity update type.</param>
    /// <typeparam name="T">The type of the entity update. Either <see cref="EntityUpdate"/> or
    /// <see cref="ReliableEntityUpdate"/>.</typeparam>
    /// <returns>An instance of the entity update in the packet.</returns>
    private T? FindOrCreateEntityUpdate<T>(ushort entityId, ClientUpdatePacketId packetId)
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
    /// Update an entity's position in the packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="position">The position of the entity.</param>
    public void UpdateEntityPosition(ushort entityId, Vector2 position) =>
        Sends.Add(new EntitySend { Kind = SendKind.Position, Id = entityId, Position = position }, FrameSends.Relaying);

    private void ApplyEntityPosition(ushort entityId, Vector2 position) {
        lock (Lock) {
            var entityUpdate = FindOrCreateEntityUpdate<EntityUpdate>(entityId, ClientUpdatePacketId.EntityUpdate);
            entityUpdate!.UpdateTypes.Add(EntityUpdateType.Position);
            entityUpdate.Position = position;
        }
    }

    /// <summary>
    /// Update an entity's scale in the packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="scale">The scale data of the entity.</param>
    public void UpdateEntityScale(ushort entityId, EntityUpdate.ScaleData scale) =>
        Sends.Add(new EntitySend { Kind = SendKind.Scale, Id = entityId, Scale = scale }, FrameSends.Relaying);

    private void ApplyEntityScale(ushort entityId, EntityUpdate.ScaleData scale) {
        lock (Lock) {
            var entityUpdate = FindOrCreateEntityUpdate<EntityUpdate>(entityId, ClientUpdatePacketId.EntityUpdate);
            entityUpdate!.UpdateTypes.Add(EntityUpdateType.Scale);
            entityUpdate.Scale = scale;
        }
    }

    /// <summary>
    /// Update an entity's animation in the packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="animationId">The animation ID of the entity.</param>
    /// <param name="animationWrapMode">The wrap mode of the animation of the entity.</param>
    public void UpdateEntityAnimation(ushort entityId, byte animationId, byte animationWrapMode, uint epoch,
        ushort order) => Sends.Add(new EntitySend {
        Kind = SendKind.Animation,
        Clip = new AnimationRepeats.Clip(entityId, animationId, animationWrapMode, epoch, order)
    }, FrameSends.Relaying);

    /// <summary>(coop, 0.7) Drops the clips still to be repeated to this player, who left its room.</summary>
    public void ClearAnimationRepeats() {
        Sends.Flush();  // (0.7.1) what was relayed before the leave goes before the clear, as before
        lock (Lock) {
            _animationRepeats.Clear();
            _scaleRepeats.Clear();
            _moveRepeats.EndRepeats();
        }
    }

    /// <summary>(coop, 0.7) Each body's clip in this send and its next ones, with its number (AnimationRepeats).</summary>
    private readonly AnimationRepeats _animationRepeats = new();

    /// <summary>(coop, 0.7.1) Each body's facing in this send, and a turn in its next ones too (TurnRepeats).</summary>
    private readonly TurnRepeats<EntityUpdate.ScaleData> _scaleRepeats = new(EntityUpdate.ScaleData.Same);

    /// <inheritdoc />
    protected override void BeforeSend() {
        foreach (var (id, move) in _moveRepeats.Due(MoveRepeats.NowMs)) {
            var playerUpdate = FindOrCreatePacketData<PlayerUpdate>(id, ClientUpdatePacketId.PlayerUpdate);
            playerUpdate.UpdateTypes.Add(PlayerUpdateType.Animation);
            playerUpdate.AnimationInfos.Add(move);
        }

        foreach (var (id, scale) in _scaleRepeats.Due()) ApplyEntityScale(id, scale.Copy());

        foreach (var clip in _animationRepeats.Due()) {
            var entityUpdate = FindOrCreateEntityUpdate<EntityUpdate>(clip.Id, ClientUpdatePacketId.EntityUpdate);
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
    public void UpdateEntityIsActive(ushort entityId, bool isActive, uint epoch, ushort number) =>
        Sends.Add(new EntitySend { Kind = SendKind.Active, Id = entityId, IsActive = isActive, Epoch = epoch, Number = number },
            FrameSends.Relaying);

    private void ApplyEntityIsActive(ushort entityId, bool isActive, uint epoch, ushort number) {
        lock (Lock) {
            var entityUpdate =
                FindOrCreateEntityUpdate<ReliableEntityUpdate>(entityId, ClientUpdatePacketId.ReliableEntityUpdate);
            entityUpdate!.UpdateTypes.Add(EntityUpdateType.Active);
            entityUpdate.IsActive = isActive;
            entityUpdate.ActiveEpoch = epoch;
            entityUpdate.ActiveNumber = number;
        }
    }

    /// <summary>
    /// Add data to an entity's update in the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="data">The list of entity network data to add.</param>
    public void AddEntityData(ushort entityId, List<EntityNetworkData> data) =>
        Sends.Add(new EntitySend { Kind = SendKind.Data, Id = entityId, Data = data }, FrameSends.Relaying);

    private void ApplyEntityData(ushort entityId, List<EntityNetworkData> data) {
        lock (Lock) {
            var entityUpdate =
                FindOrCreateEntityUpdate<ReliableEntityUpdate>(entityId, ClientUpdatePacketId.ReliableEntityUpdate);
            entityUpdate!.UpdateTypes.Add(EntityUpdateType.Data);

            foreach (var entityNetworkData in data) {
                entityUpdate.GenericData.Add(entityNetworkData.Clone());
            }
        }
    }

    /// <summary>
    /// Add host entity FSM data to the current packet.
    /// </summary>
    /// <param name="entityId">The ID of the entity.</param>
    /// <param name="fsmIndex">The index of the FSM of the entity.</param>
    /// <param name="data">The host FSM data to add.</param>
    public void AddEntityHostFsmData(ushort entityId, byte fsmIndex, EntityHostFsmData data) {
        // a copy of it as it is now: the received packet's may go back to its pool before the hand-over
        var copy = ObjectPool<EntityHostFsmData>.Get();
        copy.MergeData(data);
        Sends.Add(new EntitySend { Kind = SendKind.HostFsm, Id = entityId, FsmIndex = fsmIndex, Fsm = copy },
            FrameSends.Relaying);
    }

    private void ApplyEntityHostFsmData(ushort entityId, byte fsmIndex, EntityHostFsmData data) {
        lock (Lock) {
            var entityUpdate =
                FindOrCreateEntityUpdate<ReliableEntityUpdate>(entityId, ClientUpdatePacketId.ReliableEntityUpdate);
            entityUpdate!.UpdateTypes.Add(EntityUpdateType.HostFsm);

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
    /// Set that the receiving player should become scene host of their current scene.
    /// </summary>
    /// <param name="sceneName">The name of the scene in which the player becomes scene host.</param>
    /// <param name="sceneHostEpoch">The scene-host epoch assigned by the server.</param>
    /// <param name="demote">If true, demotes the player from scene host to client.</param>
    public void SetSceneHostTransfer(string sceneName, uint sceneHostEpoch, bool demote = false) {
        var hostTransfer = new HostTransfer { SceneName = sceneName, Demote = demote, SceneHostEpoch = sceneHostEpoch };

        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ClientUpdatePacketId.SceneHostTransfer, hostTransfer);
        }
    }

    /// <summary>
    /// Add player death data to the current packet.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    public void AddPlayerDeathData(ushort id) {
        lock (Lock) {
            FindOrCreatePacketData<GenericClientData>(id, ClientUpdatePacketId.PlayerDeath);
        }
    }

    /// <summary>
    /// Add a player setting update to the current packet for the receiving player.
    /// </summary>
    /// <param name="team">An optional team, if the player's team changed, or null if no such team was supplied.
    /// </param>
    /// <param name="skinId">An optional byte for the ID of the skin, if the player's skin changed, or null if no skin
    /// ID was supplied.</param>
    public void AddPlayerSettingUpdateData(Team? team = null, byte? skinId = null) {
        if (!team.HasValue && !skinId.HasValue) {
            return;
        }

        lock (Lock) {
            _latestSettings.Note((true, 0), new(team, skinId, null, null));
            var playerSettingUpdate = FindOrCreatePacketData(
                ClientUpdatePacketId.PlayerSetting,
                packetData => packetData.Self,
                () => new ClientPlayerSettingUpdate { Self = true }
            );

            if (team.HasValue) {
                playerSettingUpdate.UpdateTypes.Add(PlayerSettingUpdateType.Team);
                playerSettingUpdate.Team = team.Value;
            }

            if (skinId.HasValue) {
                playerSettingUpdate.UpdateTypes.Add(PlayerSettingUpdateType.Skin);
                playerSettingUpdate.SkinId = skinId.Value;
            }
        }
    }

    /// <summary>
    /// Add a player setting update to the current packet for another player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="team">An optional team, if the player's team changed, or null if no such team was supplied.
    /// </param>
    /// <param name="skinId">An optional byte for the ID of the skin, if the player's skin changed, or null if no such
    /// ID was supplied.</param>
    /// <param name="crestType">The type of crest that the player has switched to.</param>
    /// <param name="targetable">Whether enemies may target the player, if that changed.</param>
    public void AddOtherPlayerSettingUpdateData(
        ushort id,
        Team? team = null,
        byte? skinId = null,
        CrestType? crestType = null,
        bool? targetable = null
    ) {
        if (!team.HasValue && !skinId.HasValue && !crestType.HasValue && !targetable.HasValue) {
            return;
        }

        lock (Lock) {
            _latestSettings.Note((false, id), new(team, skinId, crestType, targetable));
            var playerSettingUpdate = FindOrCreatePacketData(
                ClientUpdatePacketId.PlayerSetting,
                packetData => packetData.Id == id && !packetData.Self,
                () => new ClientPlayerSettingUpdate { Id = id }
            );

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

    /// <summary>
    /// Update the server settings in the current packet.
    /// </summary>
    /// <param name="serverSettings">The ServerSettings instance.</param>
    public void UpdateServerSettings(ServerSettings serverSettings) {
        var serverSettingsUpdate = new ServerSettingsUpdate { ServerSettings = serverSettings };

        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(ClientUpdatePacketId.ServerSettingsUpdated, serverSettingsUpdate);
        }
    }

    /// <summary>
    /// Set that the client is disconnected from the server with the given reason.
    /// </summary>
    /// <param name="reason">The reason for the disconnect.</param>
    public void SetDisconnect(DisconnectReason reason) {
        var serverClientDisconnect = new ServerClientDisconnect { Reason = reason };

        lock (Lock) {
            CurrentUpdatePacket.SetSendingPacketData(
                ClientUpdatePacketId.ServerClientDisconnect,
                serverClientDisconnect
            );
        }
    }

    /// <summary>
    /// Add a chat message to the current packet.
    /// </summary>
    /// <param name="message">The string message.</param>
    public void AddChatMessage(string message) {
        lock (Lock) {
            var packetDataCollection = GetOrCreateCollection<ChatMessage>(ClientUpdatePacketId.ChatMessage);
            packetDataCollection.DataInstances.Add(new ChatMessage { Message = message });
        }
    }

    /// <summary>
    /// Set save update data.
    /// </summary>
    /// <param name="index">The index of the save data entry.</param>
    /// <param name="value">The array of bytes that represents the changed value.</param>
    /// <param name="claim">(coop) The refused action this update answers with the server's value, or "".</param>
    /// <param name="number">(coop, 0.4 World A) Its place in the server's order of shared writes, or 0.</param>
    /// <param name="own">(coop, 0.4 World A) The answer to the player's own write (SaveOrder).</param>
    public void SetSaveUpdate(ushort index, byte[] value, string claim = "", ulong number = 0, bool own = false) {
        lock (Lock) {
            var saveUpdateCollection = GetOrCreateCollection<SaveUpdate>(ClientUpdatePacketId.SaveUpdate);
            saveUpdateCollection.DataInstances.Add(
                new SaveUpdate {
                    SaveDataIndex = index,
                    Value = value,
                    Claim = claim,
                    Number = number,
                    Own = own
                }
            );
        }
    }
}
