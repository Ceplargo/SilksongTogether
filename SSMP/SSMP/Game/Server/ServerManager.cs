using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using SSMP.Animation;
using SSMP.Api.Command.Server;
using SSMP.Api.Eventing.ServerEvents;
using SSMP.Api.Server;
using SSMP.Eventing;
using SSMP.Eventing.ServerEvents;
using SSMP.Game.Client.Entity;
using SSMP.Game.Client.Entity.Component;
using SSMP.Game.Command.Server;
using SSMP.Game.Server.Auth;
using SSMP.Game.Settings;
using SSMP.Logging;
using SSMP.Math;
using SSMP.Networking;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using SSMP.Networking.Server;
using SSMP.Networking.Transport.Common;
using SSMP.Game.Server.Save;
using SSMP.Game.Client.Save;
using SSMP.Game.Client.Save.Complex;
using SSMP.Util;

// ReSharper disable InconsistentlySynchronizedField

namespace SSMP.Game.Server;

/// <summary>
/// Class that manages the server state (similar to ClientManager). For example the current scene of
/// each player, to prevent sending redundant traffic.
/// </summary>
internal abstract partial class ServerManager : IServerManager {
    #region Internal server manager variables and properties

    /// <summary>
    /// The name of the authorized file.
    /// </summary>
    private const string AuthorizedFileName = "authorized.json";

    /// <summary>
    /// The maximum length of a username, for validation purposes in multiple places.
    /// </summary>
    public const int MaxUsernameLength = UsernameRules.MaxLength;

    /// <summary>
    /// The net server instance.
    /// </summary>
    private readonly NetServer _netServer;

    /// <summary>
    /// The packet manager instance for register and deregistering packet handlers.
    /// </summary>
    private readonly PacketManager _packetManager;

    /// <summary>
    /// Dictionary mapping player IDs to their server player data instances.
    /// </summary>
    private readonly ConcurrentDictionary<ushort, ServerPlayerData> _playerData;

    /// <summary>
    /// The save data each joining player was sent, kept until the player first enters a room: values that changed in
    /// between are sent to the player then, since updates sent while it was still connecting did not reach it.
    /// </summary>
    private readonly ConcurrentDictionary<ushort, Dictionary<ushort, byte[]>> _joinSaves = new();

    /// <summary>
    /// (coop, 0.3.22) The chat lines for the deliveries the host's start reset, told once to each player who joins.
    /// </summary>
    protected readonly List<string> DeliveryResetLines = [];

    /// <summary>The auth keys of the players told <see cref="DeliveryResetLines"/>.</summary>
    private readonly HashSet<string> _toldResets = [];

    /// <summary>
    /// The numbers of the save updates applied from each player (by auth key) in this server run, kept over
    /// disconnects, so each update is applied once. Read and written under the ServerSaveData lock.
    /// </summary>
    private readonly Dictionary<string, AppliedSaveNumbers> _appliedSaveNumbers = new();

    /// <summary>
    /// (coop, 0.7.3) The dress colour each friend last had in this server run, by auth key.
    /// </summary>
    private readonly Dictionary<string, byte> _dresses = new();

    /// <summary>
    /// (coop) Which player each one-of-a-kind action of this server run belongs to (decision "The lock"). Read and
    /// written under the ServerSaveData lock.
    /// </summary>
    private ActionClaims _actionClaims = new();

    // (coop, 0.4 World A) the server's order of the shared writes it kept: the last one's number (SaveOrder)
    private ulong _saveOrder;

    /// <summary>
    /// This server run, new each time the server starts; a rejoining player's held save updates are only applied by
    /// the run they were sent to.
    /// </summary>
    private ulong _runId;

    /// <summary>
    /// Dictionary mapping entity keys to their server entity data instances.
    /// </summary>
    private readonly ConcurrentDictionary<ServerEntityKey, ServerEntityData> _entityData;

    /// <summary>
    /// Dictionary mapping scene names to their current scene host epochs.
    /// </summary>
    private readonly ConcurrentDictionary<string, uint> _sceneHostEpochs;

    /// <summary>
    /// The white-list for managing player logins.
    /// </summary>
    private readonly WhiteList _whiteList;

    /// <summary>
    /// Authorized list for managing player permission.
    /// </summary>
    private readonly AuthKeyList _authorizedList;

    /// <summary>
    /// The list of banned users.
    /// </summary>
    private readonly BanList _banList;

    /// <summary>
    /// The server settings.
    /// </summary>
    public readonly ServerSettings InternalServerSettings;

    /// <summary>
    /// Lock to synchronize Start/Stop operations, ensuring cleanup completes before restart.
    /// </summary>
    private readonly object _serverStateLock = new();

    /// <summary>
    /// The server command manager instance.
    /// </summary>
    protected readonly ServerCommandManager CommandManager;

    /// <summary>
    /// The addon manager instance.
    /// </summary>
    protected readonly ServerAddonManager AddonManager;

    /// <summary>
    /// Whether full synchronisation is enabled for the server.
    /// </summary>
    protected bool FullSynchronisation;

    /// <summary>
    /// Whether the hosted save has fixed its item sharing value, so the setting may not change.
    /// </summary>
    internal bool ItemSharingLocked { get; set; }

    /// <summary>
    /// The save data for the server. The instance will be created in the constructor and is passed around to other
    /// objects. Therefore, it should not change instances.
    /// </summary>
    protected readonly ServerSaveData ServerSaveData;

    #endregion

    #region Internal server manager commands

    /// <summary>
    /// The help command.
    /// </summary>
    private readonly IServerCommand _helpCommand;

    /// <summary>
    /// The list command.
    /// </summary>
    private readonly IServerCommand _listCommand;

    /// <summary>
    /// The whitelist command.
    /// </summary>
    private readonly IServerCommand _whiteListCommand;

    /// <summary>
    /// The authorize command.
    /// </summary>
    private readonly IServerCommand _authorizeCommand;

    /// <summary>
    /// The announce command.
    /// </summary>
    private readonly IServerCommand _announceCommand;

    /// <summary>
    /// The bug command.
    /// </summary>
    private readonly IServerCommand _bugCommand;

    /// <summary>
    /// The ban command.
    /// </summary>
    private readonly IServerCommand _banCommand;

    /// <summary>
    /// The kick command.
    /// </summary>
    private readonly IServerCommand _kickCommand;

    /// <summary>
    /// The team command.
    /// </summary>
    private readonly IServerCommand _teamCommand;

    /// <summary>
    /// The skin command.
    /// </summary>
    private readonly IServerCommand _skinCommand;

    /// <summary>
    /// The copy save command.
    /// </summary>
    private readonly IServerCommand _copySaveCommand;

    #endregion

    #region IServerManager properties

    /// <inheritdoc />
    public IReadOnlyCollection<IServerPlayer> Players => new List<IServerPlayer>(_playerData.Values);

    /// <inheritdoc />
    public IServerSettings ServerSettings => InternalServerSettings;

    /// <inheritdoc />
    public event Action<IServerPlayer>? PlayerConnectEvent;

    /// <inheritdoc />
    public event Action<IServerPlayer>? PlayerDisconnectEvent;

    /// <inheritdoc />
    public event Action<IServerPlayer>? PlayerEnterSceneEvent;

    /// <inheritdoc />
    public event Action<IServerPlayer>? PlayerLeaveSceneEvent;

    /// <inheritdoc />
    public event Action<IServerPlayer, Team>? PlayerTeamChangedEvent;

    /// <inheritdoc />
    public event Action<IPlayerChatEvent>? PlayerChatEvent;

    /// <inheritdoc />
    public event Action? ServerShutdownEvent;

    #endregion

    /// <summary>
    /// Constructs the server manager.
    /// </summary>
    /// <param name="netServer">The net server instance.</param>
    /// <param name="packetManager">The packet manager instance.</param>
    /// <param name="serverSettings">The server settings.</param>
    protected ServerManager(
        NetServer netServer,
        PacketManager packetManager,
        ServerSettings serverSettings
    ) {
        _netServer = netServer;
        _packetManager = packetManager;
        InternalServerSettings = serverSettings;
        _playerData = new ConcurrentDictionary<ushort, ServerPlayerData>();
        _entityData = new ConcurrentDictionary<ServerEntityKey, ServerEntityData>();
        _sceneHostEpochs = new ConcurrentDictionary<string, uint>();

        CommandManager = new ServerCommandManager();
        var eventAggregator = new EventAggregator();

        var serverApi = new ServerApi(this, CommandManager, _netServer, eventAggregator);
        AddonManager = new ServerAddonManager(serverApi);

        ServerSaveData = new ServerSaveData();

        // Load the lists
        _whiteList = WhiteList.LoadFromFile();
        _authorizedList = AuthKeyList.LoadFromFile(AuthorizedFileName);
        _banList = BanList.LoadFromFile();

        _listCommand = new ListCommand(this);
        _whiteListCommand = new WhiteListCommand(_whiteList, this);
        _authorizeCommand = new AuthorizeCommand(_authorizedList, this);
        _announceCommand = new AnnounceCommand(_playerData, _netServer);
        _bugCommand = new BugCommand(_playerData, _netServer);
        _banCommand = new BanCommand(_banList, this);
        _kickCommand = new KickCommand(this);
        _teamCommand = new TeamCommand(this);
        _skinCommand = new SkinCommand(this);
        _helpCommand = new HelpCommand(this);
        _copySaveCommand = new CopySaveCommand(this, ServerSaveData);
    }

    /// <summary>
    /// Gets the next scene host epoch for the given scene name, incrementing it if it already exists.
    /// </summary>
    /// <param name="sceneName">The name of the scene.</param>
    /// <returns>The next scene host epoch.</returns>
    private uint GetNextSceneHostEpoch(string sceneName) {
        return _sceneHostEpochs.AddOrUpdate(sceneName, 1, (_, current) => current + 1);
    }

    #region Internal server manager methods

    /// <summary>
    /// Initializes the server manager.
    /// </summary>
    public virtual void Initialize() {
        // Register a timeout handler
        _netServer.ClientTimeoutEvent += OnClientTimeout;

        // Register server shutdown handler
        _netServer.ShutdownEvent += OnServerShutdown;

        // Register a handler for when a client wants to connect
        _netServer.ConnectionRequestEvent += OnConnectionRequest;
    }

    /// <summary>
    /// Register the default server commands.
    /// </summary>
    protected virtual void RegisterCommands() {
        CommandManager.RegisterCommand(_listCommand);
        CommandManager.RegisterCommand(_whiteListCommand);
        CommandManager.RegisterCommand(_authorizeCommand);
        CommandManager.RegisterCommand(_announceCommand);
        CommandManager.RegisterCommand(_bugCommand);
        CommandManager.RegisterCommand(_banCommand);
        CommandManager.RegisterCommand(_kickCommand);
        CommandManager.RegisterCommand(_teamCommand);
        CommandManager.RegisterCommand(_skinCommand);
        CommandManager.RegisterCommand(_helpCommand);

        if (FullSynchronisation) {
            CommandManager.RegisterCommand(_copySaveCommand);
        }
    }

    /// <summary>
    /// Deregister the default server commands.
    /// </summary>
    protected virtual void DeregisterCommands() {
        CommandManager.DeregisterCommand(_listCommand);
        CommandManager.DeregisterCommand(_whiteListCommand);
        CommandManager.DeregisterCommand(_authorizeCommand);
        CommandManager.DeregisterCommand(_announceCommand);
        CommandManager.DeregisterCommand(_bugCommand);
        CommandManager.DeregisterCommand(_banCommand);
        CommandManager.DeregisterCommand(_kickCommand);
        CommandManager.DeregisterCommand(_teamCommand);
        CommandManager.DeregisterCommand(_skinCommand);
        CommandManager.DeregisterCommand(_helpCommand);

        if (FullSynchronisation) {
            CommandManager.DeregisterCommand(_copySaveCommand);
        }
    }

    /// <summary>
    /// Register the packet handlers for handling incoming packet data.
    /// </summary>
    private void RegisterPacketHandlers() {
        Logger.Debug("Registering packet handlers");

        _packetManager.RegisterServerUpdatePacketHandler<ServerPlayerEnterScene>(
            ServerUpdatePacketId.PlayerEnterScene,
            OnClientEnterScene
        );
        _packetManager.RegisterServerUpdatePacketHandler<ServerPlayerLeaveScene>(
            ServerUpdatePacketId.PlayerLeaveScene,
            OnClientLeaveScene
        );
        _packetManager.RegisterServerUpdatePacketHandler<PlayerUpdate>(
            ServerUpdatePacketId.PlayerUpdate,
            OnPlayerUpdate
        );
        _packetManager.RegisterServerUpdatePacketHandler<PlayerMapUpdate>(
            ServerUpdatePacketId.PlayerMapUpdate,
            OnPlayerMapUpdate
        );
        _packetManager.RegisterServerUpdatePacketHandler(
            ServerUpdatePacketId.PlayerDisconnect,
            OnPlayerDisconnect
        );
        _packetManager.RegisterServerUpdatePacketHandler(
            ServerUpdatePacketId.PlayerDeath,
            OnPlayerDeath
        );
        _packetManager.RegisterServerUpdatePacketHandler<ChatMessage>(
            ServerUpdatePacketId.ChatMessage,
            OnChatMessage
        );
        _packetManager.RegisterServerUpdatePacketHandler<ServerSettingsUpdate>(
            ServerUpdatePacketId.ServerSettings,
            OnServerSettingsUpdate
        );
        _packetManager.RegisterServerUpdatePacketHandler<ServerPlayerSettingUpdate>(
            ServerUpdatePacketId.PlayerSetting,
            OnPlayerSettingUpdate
        );

        if (FullSynchronisation) {
            _packetManager.RegisterServerUpdatePacketHandler<EntitySpawn>(
                ServerUpdatePacketId.EntitySpawn,
                OnEntitySpawn
            );
            _packetManager.RegisterServerUpdatePacketHandler<EntityUpdate>(
                ServerUpdatePacketId.EntityUpdate,
                OnEntityUpdate
            );
            _packetManager.RegisterServerUpdatePacketHandler<ReliableEntityUpdate>(
                ServerUpdatePacketId.ReliableEntityUpdate,
                OnReliableEntityUpdate
            );
            _packetManager.RegisterServerUpdatePacketHandler<SaveUpdate>(
                ServerUpdatePacketId.SaveUpdate,
                OnSaveUpdate
            );
        }
    }

    /// <summary>
    /// Deregister the packet handlers for handling incoming packet data.
    /// </summary>
    private void DeregisterPacketHandlers() {
        Logger.Debug("Deregistering packet handlers");

        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.PlayerEnterScene);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.PlayerLeaveScene);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.PlayerUpdate);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.PlayerMapUpdate);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.PlayerDisconnect);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.PlayerDeath);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.ChatMessage);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.ServerSettings);
        _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.PlayerSetting);

        if (FullSynchronisation) {
            _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.EntitySpawn);
            _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.EntityUpdate);
            _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.ReliableEntityUpdate);
            _packetManager.DeregisterServerUpdatePacketHandler(ServerUpdatePacketId.SaveUpdate);
        }
    }

    /// <summary>
    /// Starts a server with the given port.
    /// </summary>
    /// <param name="port">The port the server should run on.</param>
    /// <param name="fullSynchronisation">Whether full synchronisation should be enabled.</param>
    /// <param name="transportServer">The transport server to use.</param>
    public virtual void Start(int port, bool fullSynchronisation, IEncryptedTransportServer transportServer) {
        lock (_serverStateLock) {
            // Stop existing server (including deregistering commands)
            if (_netServer.IsStarted) {
                Logger.Info("Server was running, shutting it down before starting");
                StopInternal();
            }

            FullSynchronisation = fullSynchronisation;
            _runId = (ulong) DateTime.UtcNow.Ticks;
            _dresses.Clear();
            lock (ServerSaveData) {
                _appliedSaveNumbers.Clear();
                _actionClaims = new ActionClaims();
            }

            RegisterCommands();
            RegisterPacketHandlers();

            // Start server again with given port
            _netServer.Start(port, transportServer);
        }
    }

    /// <summary>
    /// Stops the currently running server.
    /// </summary>
    /// <param name="reason">(coop, 0.7.4) What the players are told.</param>
    public void Stop(DisconnectReason reason = DisconnectReason.Shutdown) {
        lock (_serverStateLock) {
            StopInternal(reason);
        }
    }

    /// <summary>
    /// Internal stop logic without locking (called from Start and Stop).
    /// </summary>
    private void StopInternal(DisconnectReason reason = DisconnectReason.Shutdown) {
        if (!_netServer.IsStarted) return;

        try {
            if (_playerData.Values.FirstOrDefault(player => player.AuthKey == ServerSaveData.HostAuthKey) is { } host) {
                host.SaidGoodbye = true;  // (coop, 0.7.4) the server stops by the host's own quit
            }

            ServerStoppingEvent?.Invoke();
        } catch (Exception e) {
            Logger.Error($"Exception thrown while invoking ServerStopping event:\n{e}");
        }

        // Before shutting down, send TCP packets to all clients indicating
        // that the server is shutting down
        _netServer.SetDataForAllClients(updateManager => { updateManager.SetDisconnect(reason); });

        _netServer.Stop();

        DeregisterCommands();
        DeregisterPacketHandlers();

        _playerData.Clear();
        _entityData.Clear();
    }

    /// <summary>
    /// Authorizes a given authentication key.
    /// </summary>
    /// <param name="authKey">The authentication key to authorize.</param>
    public void AuthorizeKey(string authKey) {
        _authorizedList.Add(authKey);
    }

    /// <summary>
    /// Called when the server settings are updated, and need to be broadcast.
    /// </summary>
    public void OnUpdateServerSettings() {
        if (!_netServer.IsStarted) {
            return;
        }

        _netServer.SetDataForAllClients(updateManager => { updateManager.UpdateServerSettings(InternalServerSettings); }
        );
    }

    /// <summary>
    /// Callback method for when a player enters a scene.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="playerEnterScene">The ServerPlayerEnterScene packet data.</param>
    private void OnClientEnterScene(ushort id, ServerPlayerEnterScene playerEnterScene) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received EnterScene data from {id}, but player is not in mapping");
            return;
        }

        var newSceneName = playerEnterScene.NewSceneName;

        Logger.Info($"Received EnterScene data from ({id}, {playerData.Username}), new scene: {newSceneName}");

        // Entering a room is leaving the one before. After a normal room change Unity gives the old scene no name, so
        // the game seldom sends its leave: without this the room's scene host would never move on to a player left
        // there, and a scene host flag from the old room would hand this room to its host again when this player goes
        if (playerData.CurrentScene.Length > 0 && playerData.CurrentScene != newSceneName) {
            HandlePlayerLeaveScene(id, false, false, playerData.CurrentScene);

            try {
                PlayerLeaveSceneEvent?.Invoke(playerData);
            } catch (Exception e) {
                Logger.Error($"Exception thrown while invoking PlayerLeaveScene event:\n{e}");
            }
        }

        // Store it in their PlayerData object
        playerData.CurrentScene = newSceneName;
        playerData.Position = playerEnterScene.Position;
        playerData.Scale = playerEnterScene.Scale;
        playerData.AnimationId = playerEnterScene.AnimationClipId;

        OnClientEnterScene(playerData);
        SendChangesSinceJoin(playerData);

        try {
            PlayerEnterSceneEvent?.Invoke(playerData);
        } catch (Exception e) {
            Logger.Error($"Exception thrown while invoking PlayerEnterScene event:\n{e}");
        }
    }

    /// <summary>
    /// Method that handles a player entering a scene.
    /// </summary>
    /// <param name="playerData">The ServerPlayerData corresponding to the player.</param>
    private void OnClientEnterScene(ServerPlayerData playerData) {
        var enterSceneList = new List<ClientPlayerEnterScene>();
        var alreadyPlayersInScene = false;
        var othersDead = new List<bool>();

        foreach (var (key, otherPlayerData) in _playerData) {
            // Skip source player
            if (key == playerData.Id) {
                continue;
            }

            if (otherPlayerData.CurrentScene == playerData.CurrentScene) othersDead.Add(otherPlayerData.Dead);

            // Send the packet to all clients on the new scene
            // to indicate that this client has entered their scene
            if (otherPlayerData.CurrentScene.Equals(playerData.CurrentScene)) {
                // (coop, 0.7.4) nobody hears that one dead for good is in their room (ServerManager.Dead.cs)
                if (!playerData.Dead) {
                    Logger.Debug($"Sending EnterScene data to {key}");

                    _netServer.GetUpdateManagerForClient(key)?.AddPlayerEnterSceneData(
                        playerData.Id,
                        playerData.CurrentScene,
                        playerData.Position ?? Vector2.Zero,
                        playerData.Scale,
                        playerData.AnimationId
                    );
                }

                if (otherPlayerData.Dead) continue;

                Logger.Debug($"Sending that {key} is already in scene to {playerData.Id}");

                alreadyPlayersInScene = true;

                // Also send a packet to the client that switched scenes,
                // notifying that these players are already in this new scene.
                enterSceneList.Add(
                    new ClientPlayerEnterScene {
                        Id = key,
                        SceneName = otherPlayerData.CurrentScene,
                        Position = otherPlayerData.Position ?? Vector2.Zero,
                        Scale = otherPlayerData.Scale,
                        AnimationClipId = otherPlayerData.AnimationId
                    }
                );
            }
        }

        var entitySpawnList = new List<EntitySpawn>();
        var entityUpdateList = new List<EntityUpdate>();
        var reliableEntityUpdateList = new List<ReliableEntityUpdate>();
        var makeEnteringPlayerHost = false;
        var sceneHostEpoch = 0u;

        if (FullSynchronisation) {
            foreach (var (entityKey, entityData) in _entityData) {
                // Check which entities are actually in the scene that the player is entering
                if (!entityKey.Scene.Equals(playerData.CurrentScene)) {
                    continue;
                }

                if (entityData.Spawned) {
                    Logger.Info(
                        $"Sending that entity '{entityKey.EntityId}' has spawned in the scene to '{playerData.Id}'"
                    );

                    var entitySpawn = new EntitySpawn {
                        Id = entityKey.EntityId,
                        SpawningType = entityData.SpawningType,
                        SpawnedType = entityData.SpawnedType
                    };

                    entitySpawnList.Add(entitySpawn);
                }

                Logger.Info($"Sending that entity '{entityKey.EntityId}' is already in scene to '{playerData.Id}'");

                var entityUpdate = new EntityUpdate {
                    Id = entityKey.EntityId
                };

                if (entityData.Position != null) {
                    entityUpdate.UpdateTypes.Add(EntityUpdateType.Position);
                    entityUpdate.Position = entityData.Position;
                }

                if (!entityData.Scale.IsEmpty) {
                    entityUpdate.UpdateTypes.Add(EntityUpdateType.Scale);
                    entityUpdate.Scale = entityData.Scale;
                }

                if (entityData.AnimationId.HasValue) {
                    entityUpdate.UpdateTypes.Add(EntityUpdateType.Animation);

                    entityUpdate.AnimationId = entityData.AnimationId.Value;
                    entityUpdate.AnimationWrapMode = entityData.AnimationWrapMode;
                    entityUpdate.AnimationEpoch = entityData.AnimationEpoch;
                    entityUpdate.AnimationOrder = entityData.AnimationOrder;
                }

                var reliableEntityUpdate = new ReliableEntityUpdate {
                    Id = entityKey.EntityId
                };

                if (entityData.IsActive.HasValue) {
                    reliableEntityUpdate.UpdateTypes.Add(EntityUpdateType.Active);
                    reliableEntityUpdate.IsActive = entityData.IsActive.Value;
                    reliableEntityUpdate.ActiveEpoch = entityData.ActiveEpoch;
                    reliableEntityUpdate.ActiveNumber = entityData.ActiveNumber;
                }

                if (entityData.GenericData.Count > 0) {
                    reliableEntityUpdate.UpdateTypes.Add(EntityUpdateType.Data);

                    foreach (var genericData in entityData.GenericData) {
                        reliableEntityUpdate.GenericData.Add(genericData.Clone());
                    }
                }

                if (entityData.HostFsmData.Count > 0) {
                    reliableEntityUpdate.UpdateTypes.Add(EntityUpdateType.HostFsm);

                    foreach (var pair in entityData.HostFsmData) {
                        reliableEntityUpdate.HostFsmData[pair.Key] = pair.Value;
                    }
                }

                entityUpdateList.Add(entityUpdate);
                reliableEntityUpdateList.Add(reliableEntityUpdate);
            }

            var isReturningPreviousHost = playerData.LastHostedScene == playerData.CurrentScene;
            var shouldDemoteCurrentHost = alreadyPlayersInScene && isReturningPreviousHost;
            makeEnteringPlayerHost = RoomRunner.Enters(playerData.Dead, isReturningPreviousHost, othersDead);

            if (shouldDemoteCurrentHost) {
                var epoch = GetNextSceneHostEpoch(playerData.CurrentScene);
                foreach (var (key, otherPlayerData) in _playerData) {
                    if (key == playerData.Id) continue;
                    if (otherPlayerData.CurrentScene != playerData.CurrentScene) continue;

                    if (otherPlayerData.IsSceneHost) {
                        otherPlayerData.IsSceneHost = false;

                        _netServer
                            .GetUpdateManagerForClient(key)
                            ?.SetSceneHostTransfer(playerData.CurrentScene, epoch, demote: true);

                        Logger.Info(
                            $"Demoted player {key} ({otherPlayerData.Username}) in scene {playerData.CurrentScene} since the previous host {playerData.Id} ({playerData.Username}) re-entered (epoch {epoch})"
                        );
                    } else {
                        _netServer
                            .GetUpdateManagerForClient(key)
                            ?.SetSceneHostTransfer(playerData.CurrentScene, epoch, demote: true);
                    }
                }
            }

            if (makeEnteringPlayerHost) {
                Logger.Debug($"Making {playerData.Id} the scene host");
                playerData.IsSceneHost = true;
            }

            playerData.LastHostedScene = null;
            sceneHostEpoch = _sceneHostEpochs.GetOrAdd(playerData.CurrentScene, 0u);
        }

        _netServer.GetUpdateManagerForClient(playerData.Id)?.AddPlayerAlreadyInSceneData(
            enterSceneList,
            entitySpawnList,
            entityUpdateList,
            reliableEntityUpdateList,
            FullSynchronisation && makeEnteringPlayerHost,
            sceneHostEpoch
        );
    }

    /// <summary>
    /// Callback method for when a player leaves a scene.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="playerLeaveScene">The leave scene data for the player.</param>
    private void OnClientLeaveScene(ushort id, ServerPlayerLeaveScene playerLeaveScene) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received LeaveScene data from {id}, but player is not in mapping");
            return;
        }

        // The player's next room came first, and entering it already counted as leaving this one
        if (playerData.CurrentScene != playerLeaveScene.SceneName) {
            Logger.Info($"LeaveScene data from {id} for {playerLeaveScene.SceneName}, a room it has already left");
            return;
        }

        HandlePlayerLeaveScene(id, false, false, playerLeaveScene.SceneName);

        try {
            PlayerLeaveSceneEvent?.Invoke(playerData);
        } catch (Exception e) {
            Logger.Error($"Exception thrown while invoking PlayerLeaveScene event:\n{e}");
        }
    }

    /// <summary>
    /// Callback method for when a player update is received.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="playerUpdate">The PlayerUpdate packet data.</param>
    private void OnPlayerUpdate(ushort id, PlayerUpdate playerUpdate) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received PlayerUpdate data, but player with ID {id} is not in mapping");
            return;
        }

        if (playerData.Dead) return;  // (coop, 0.7.4) nobody sees one dead for good

        if (playerUpdate.UpdateTypes.Contains(PlayerUpdateType.Position)) {
            playerData.Position = playerUpdate.Position;

            foreach (var (otherId, otherPd) in _playerData) {
                if (otherId == id) {
                    continue;
                }

                if (!string.Equals(otherPd.CurrentScene, playerData.CurrentScene)) {
                    continue;
                }

                _netServer.GetUpdateManagerForClient(otherId)?.UpdatePlayerPosition(id, playerUpdate.Position);
            }
        }

        if (playerUpdate.UpdateTypes.Contains(PlayerUpdateType.Scale)) {
            playerData.Scale = playerUpdate.Scale;

            foreach (var (otherId, otherPd) in _playerData) {
                if (otherId == id) {
                    continue;
                }

                if (!string.Equals(otherPd.CurrentScene, playerData.CurrentScene)) {
                    continue;
                }

                _netServer.GetUpdateManagerForClient(otherId)?.UpdatePlayerScale(id, playerUpdate.Scale);
            }
        }

        if (playerUpdate.UpdateTypes.Contains(PlayerUpdateType.MapPosition)) {
            playerData.MapPosition = playerUpdate.MapPosition;

            // If the player does not have an active map icon, we do not send the map position update
            if (!playerData.HasMapIcon) {
                return;
            }

            // If the map icons need to be broadcast, we add the data to the next packet
            if (InternalServerSettings.AlwaysShowMapIcons || InternalServerSettings.OnlyBroadcastMapIconWithCompass) {
                foreach (var idPlayerDataPair in _playerData) {
                    if (idPlayerDataPair.Key == id) {
                        continue;
                    }

                    _netServer.GetUpdateManagerForClient(idPlayerDataPair.Key)?
                        .UpdatePlayerMapPosition(id, playerUpdate.MapPosition);
                }
            }
        }

        if (playerUpdate.UpdateTypes.Contains(PlayerUpdateType.Animation)) {
            // (coop, 0.7.3) each move comes in three sends and is relayed once, in three sends of the server's own
            var animationInfos = playerUpdate.AnimationInfos
                .Where(move => playerData.Moves.Takes(move, MoveRepeats.NowMs)).ToList();

            // Check whether there is any animation info to be stored
            if (animationInfos.Count != 0) {
                // Find the last animation clip that is not a custom clip to set as the players animation ID
                // Since that is the last clip that the player updated
                for (var i = animationInfos.Count - 1; i >= 0; i--) {
                    var clipId = animationInfos[i].ClipId;
                    if (AnimationClips.IsPose(clipId)) {
                        playerData.AnimationId = clipId;
                        break;
                    }
                }

                // Set the animation data for each player in the same scene
                foreach (var (otherId, otherPd) in _playerData) {
                    if (otherId == id) {
                        continue;
                    }

                    if (!string.Equals(otherPd.CurrentScene, playerData.CurrentScene)) {
                        continue;
                    }

                    var updateManager = _netServer.GetUpdateManagerForClient(otherId);
                    if (updateManager != null) {
                        foreach (var animationInfo in animationInfos) {
                            updateManager.UpdatePlayerAnimation(
                                id,
                                animationInfo.ClipId,
                                animationInfo.Frame,
                                animationInfo.EffectInfo,
                                animationInfo.Number,
                                animationInfo.Age
                            );
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Callback method for when a player map update is received from a player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="playerMapUpdate">The PlayerMapUpdate packet data.</param>
    private void OnPlayerMapUpdate(ushort id, PlayerMapUpdate playerMapUpdate) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received PlayerMapUpdate data, but player with ID {id} is not in mapping");
            return;
        }

        if (playerData.Dead) return;  // (coop, 0.7.4)

        playerData.HasMapIcon = playerMapUpdate.HasIcon;

        foreach (var idPlayerDataPair in _playerData) {
            if (idPlayerDataPair.Key == id) {
                continue;
            }

            _netServer.GetUpdateManagerForClient(idPlayerDataPair.Key)?
                .UpdatePlayerMapIcon(id, playerData.HasMapIcon);

            if (playerData.HasMapIcon && playerData.MapPosition != null) {
                // If the player now has a map icon, we also send the map position
                _netServer.GetUpdateManagerForClient(idPlayerDataPair.Key)?
                    .UpdatePlayerMapPosition(id, playerData.MapPosition);
            }
        }
    }

    /// <summary>
    /// Callback method for when an entity spawn is received from a player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="entitySpawn">The EntitySpawn packet data.</param>
    private void OnEntitySpawn(ushort id, EntitySpawn entitySpawn) {
        if (!FullSynchronisation) {
            return;
        }

        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Info($"Received EntitySpawn data, but player with ID {id} is not in mapping");
            return;
        }

        // If the player is not the scene host, ignore this data
        if (!playerData.IsSceneHost) {
            return;
        }

        // Create the key for the entity data
        var serverEntityKey = new ServerEntityKey(
            playerData.CurrentScene,
            entitySpawn.Id
        );

        // Check with the created key whether we have an existing entry
        if (!_entityData.TryGetValue(serverEntityKey, out var entityData)) {
            // If the entry for this entity did not yet exist, we insert a new one
            entityData = new ServerEntityData();
            _entityData[serverEntityKey] = entityData;
        }

        Logger.Info(
            $"Received EntitySpawn from {id}, with entity {entitySpawn.Id}, {entitySpawn.SpawningType}, {entitySpawn.SpawnedType}"
        );

        entityData.Spawned = true;
        entityData.SpawningType = entitySpawn.SpawningType;
        entityData.SpawnedType = entitySpawn.SpawnedType;

        SendDataInSameScene(
            id,
            playerData.CurrentScene,
            otherId => {
                _netServer.GetUpdateManagerForClient(otherId)?.SetEntitySpawn(
                    entitySpawn.Id,
                    entitySpawn.SpawningType,
                    entitySpawn.SpawnedType
                );
            }
        );
    }

    /// <summary>
    /// Callback method for when an entity update is received from a player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="entityUpdate">The EntityUpdate packet data.</param>
    private void OnEntityUpdate(ushort id, EntityUpdate entityUpdate) {
        if (!FullSynchronisation) {
            return;
        }

        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received EntityUpdate data, but player with ID {id} is not in mapping");
            return;
        }

        // Create the key for the entity data
        var serverEntityKey = new ServerEntityKey(
            playerData.CurrentScene,
            entityUpdate.Id
        );

        // Check with the created key whether we have an existing entry
        if (!_entityData.TryGetValue(serverEntityKey, out var entityData)) {
            // If the entry for this entity did not yet exist, we insert a new one
            entityData = new ServerEntityData();
            _entityData[serverEntityKey] = entityData;
        }

        if (entityUpdate.UpdateTypes.Contains(EntityUpdateType.Position)) {
            SendDataInSameScene(
                id,
                playerData.CurrentScene,
                otherId => {
                    _netServer.GetUpdateManagerForClient(otherId)?.UpdateEntityPosition(
                        entityUpdate.Id,
                        entityUpdate.Position
                    );
                }
            );

            entityData.Position = entityUpdate.Position;
        }

        if (entityUpdate.UpdateTypes.Contains(EntityUpdateType.Scale)) {
            SendDataInSameScene(
                id,
                playerData.CurrentScene,
                otherId => {
                    _netServer.GetUpdateManagerForClient(otherId)?.UpdateEntityScale(
                        entityUpdate.Id,
                        entityUpdate.Scale
                    );
                }
            );

            entityData.Scale.Merge(entityUpdate.Scale);
        }

        if (entityUpdate.UpdateTypes.Contains(EntityUpdateType.Animation)) {
            SendDataInSameScene(
                id,
                playerData.CurrentScene,
                otherId => {
                    _netServer.GetUpdateManagerForClient(otherId)?.UpdateEntityAnimation(
                        entityUpdate.Id,
                        entityUpdate.AnimationId,
                        entityUpdate.AnimationWrapMode,
                        entityUpdate.AnimationEpoch,
                        entityUpdate.AnimationOrder
                    );
                }
            );

            entityData.AnimationId = entityUpdate.AnimationId;
            entityData.AnimationWrapMode = entityUpdate.AnimationWrapMode;
            entityData.AnimationEpoch = entityUpdate.AnimationEpoch;
            entityData.AnimationOrder = entityUpdate.AnimationOrder;
        }
    }

    /// <summary>
    /// Callback method for when a reliable entity update is received from a player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="entityUpdate">The ReliableEntityUpdate packet data.</param>
    private void OnReliableEntityUpdate(ushort id, ReliableEntityUpdate entityUpdate) {
        if (!FullSynchronisation) {
            return;
        }

        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received ReliableEntityUpdate data, but player with ID {id} is not in mapping");
            return;
        }

        // Create the key for the entity data
        var serverEntityKey = new ServerEntityKey(
            playerData.CurrentScene,
            entityUpdate.Id
        );

        // Check with the created key whether we have an existing entry
        if (!_entityData.TryGetValue(serverEntityKey, out var entityData)) {
            // If the entry for this entity did not yet exist, we insert a new one
            entityData = new ServerEntityData();
            _entityData[serverEntityKey] = entityData;
        }

        // (coop, 0.7.4) an airship's pirate made anew under the number of the one that died: nothing of that one is kept,
        // its states' numbers neither, as the new one counts from 0 again (CrewRebuild)
        if (playerData.IsSceneHost && entityUpdate.UpdateTypes.Contains(EntityUpdateType.Data) &&
            entityUpdate.GenericData.Any(data => data.Type == EntityComponentType.Anew)) {
            _entityData[serverEntityKey] = entityData = new ServerEntityData();
        }

        if (entityUpdate.UpdateTypes.Contains(EntityUpdateType.Active)) {
            SendDataInSameScene(
                id,
                playerData.CurrentScene,
                otherId => {
                    _netServer.GetUpdateManagerForClient(otherId)?.UpdateEntityIsActive(
                        entityUpdate.Id,
                        entityUpdate.IsActive,
                        entityUpdate.ActiveEpoch,
                        entityUpdate.ActiveNumber
                    );
                }
            );

            // (coop, 0.7 looks) a resent older state does not become the snapshot a new arrival receives (TurnOrder)
            if (entityData.IsActive == null || TurnOrder.Applies(entityUpdate.ActiveEpoch, entityUpdate.ActiveNumber,
                    entityData.ActiveEpoch, entityData.ActiveNumber)) {
                entityData.IsActive = entityUpdate.IsActive;
                entityData.ActiveEpoch = entityUpdate.ActiveEpoch;
                entityData.ActiveNumber = entityUpdate.ActiveNumber;
            }
        }

        if (entityUpdate.UpdateTypes.Contains(EntityUpdateType.Data)) {
            var filteredGenericData = new List<EntityNetworkData>(entityUpdate.GenericData.Count);

            foreach (var updateData in entityUpdate.GenericData) {
                updateData.SenderId = id;

                if (updateData.Type == EntityComponentType.ChildAnimation &&
                    (!playerData.IsSceneHost || updateData.Packet.Length != 8)) continue;

                if (updateData.Type == EntityComponentType.Health &&
                    !playerData.IsSceneHost &&
                    IsHealingHealthUpdate(updateData)) {
                    Logger.Info(
                        $"Ignoring non-host health increase for entity {entityUpdate.Id} from player {id} in scene '{playerData.CurrentScene}'"
                    );
                    continue;
                }

                filteredGenericData.Add(updateData);
            }

            if (filteredGenericData.Count > 0) {
                SendDataInSameScene(
                    id,
                    playerData.CurrentScene,
                    otherId => {
                        _netServer.GetUpdateManagerForClient(otherId)?.AddEntityData(
                            entityUpdate.Id,
                            filteredGenericData
                        );
                    }
                );
            }

            void ReplaceExistingDataWithSameType(EntityNetworkData updateData) {
                var existingData = entityData.GenericData.Find(d => d.Type == updateData.Type
                );
                if (existingData == null) {
                    entityData.GenericData.Add(updateData.Clone());
                } else {
                    // A late resend must not become the snapshot a new arrival receives.
                    if (updateData.Type == EntityComponentType.ChildAnimation) {
                        var incoming = updateData.Packet.Peek();
                        var previous = existingData.Packet.Peek();
                        if (EntityParenting.IsOldChildAnimation(incoming.ReadUInt(), incoming.ReadUShort(),
                                previous.ReadUInt(), previous.ReadUShort())) return;
                    }
                    // (coop, 0.5 enemies A) nor a child-state snapshot (the Coral Judge's shield up through her rest)
                    if (updateData.Type == EntityComponentType.ChildrenActivation) {
                        var incoming = updateData.Packet.Peek();
                        var previous = existingData.Packet.Peek();
                        if (ChildActivation.IsOld(incoming.ReadUInt(), incoming.ReadUShort(),
                                previous.ReadUInt(), previous.ReadUShort())) return;
                    }
                    // (coop, 0.7 hits) nor a stamped turn, collider, child places or depth older than the kept one (TurnOrder):
                    // by its epoch, so an old scene host's resend after the new host's state is not kept either
                    if (updateData.Type is EntityComponentType.Rotation or EntityComponentType.Collider
                            or EntityComponentType.ChildPlaces or EntityComponentType.ZPosition &&
                        TurnStamp.Older(updateData.Packet.Peek(),
                            existingData.Packet.Peek())) return;
                    // (coop, 0.7 hits) nor a box snapshot (a resent "on" after the newer "off")
                    if (updateData.Type == EntityComponentType.DamageHero) {
                        var incoming = updateData.Packet.Peek();
                        var previous = existingData.Packet.Peek();
                        if (DamageOrder.IsOld(incoming.ReadUInt(), incoming.ReadUShort(),
                                previous.ReadUInt(), previous.ReadUShort())) return;
                    }
                    var kept = updateData.Packet.Copy();
                    // (coop, 0.7.4) two changes that crossed both count in the kept health, as in the games
                    if (updateData.Type == EntityComponentType.Health) kept = JoinHealth(existingData.Packet, kept);
                    existingData.Packet = kept;
                    existingData.SenderId = updateData.SenderId;
                }
            }

            if (filteredGenericData.Count > 0) {
                foreach (var updateData in filteredGenericData) {
                    if (updateData.Type is > EntityComponentType.Death and not EntityComponentType.Anew) {
                        ReplaceExistingDataWithSameType(updateData);
                    }
                }
            }

            // the kept health with this change on it (HealthManagerComponent.SendHealth's fields)
            static Packet JoinHealth(Packet kept, Packet change) {
                var last = new Packet(kept.ToArray());
                last.ReadInt();
                var (hp, keptEpoch) = (last.ReadInt(), last.ReadUInt());
                var (previous, next, epoch) = (change.ReadInt(), change.ReadInt(), change.ReadUInt());
                var joined = new Packet();
                joined.Write(hp);
                joined.Write(StoredHealth.After(hp, keptEpoch, previous, next, epoch));
                joined.Write(System.Math.Max(keptEpoch, epoch));
                joined.Write(change.ReadFloat());
                joined.Write(change.ReadInt());
                return new Packet(joined.ToArray());
            }

            // Helper to inspect an entity health packet and check if it represents a health increase.
            // Returns: True if the update heals the entity; otherwise false.
            static bool IsHealingHealthUpdate(EntityNetworkData updateData) {
                var packet = updateData.Packet.Peek();
                var previousHp = packet.ReadInt();
                var newHp = packet.ReadInt();
                return newHp > previousHp;
            }
        }

        if (entityUpdate.UpdateTypes.Contains(EntityUpdateType.HostFsm)) {
            foreach (var (fsmIndex, data) in entityUpdate.HostFsmData) {
                if (!entityData.HostFsmData.TryGetValue(fsmIndex, out var existingData)) {
                    existingData = new EntityHostFsmData();
                    entityData.HostFsmData[fsmIndex] = existingData;
                }

                existingData.MergeData(data);

                SendDataInSameScene(
                    id,
                    playerData.CurrentScene,
                    otherId => {
                        _netServer.GetUpdateManagerForClient(otherId)?.AddEntityHostFsmData(
                            entityUpdate.Id,
                            fsmIndex,
                            data
                        );
                    }
                );
            }
        }
    }

    /// <summary>
    /// Callback method for when a player disconnect is received.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    private void OnPlayerDisconnect(ushort id) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received PlayerDisconnect data, but player with ID {id} is not in mapping");
            return;
        }

        Logger.Info($"Received PlayerDisconnect data from ({id}, {playerData.Username})");
        playerData.SaidGoodbye = true;

        ProcessPlayerDisconnect(id);
    }

    /// <summary>
    /// Internal method for disconnecting a player with the given ID for the given reason.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="reason">The reason for the disconnect.</param>
    public void InternalDisconnectPlayer(ushort id, DisconnectReason reason) {
        _netServer.GetUpdateManagerForClient(id)?.SetDisconnect(reason);

        ProcessPlayerDisconnect(id);
    }

    /// <summary>
    /// Handle a player leaving a scene by transition, disconnect or timeout.
    /// </summary>
    /// <param name="id">The ID of the player that left the scene.</param>
    /// <param name="disconnected">Whether the player disconnected from the server.</param>
    /// <param name="timeout">Whether the disconnect was due to connection timeout.</param>
    /// <param name="sceneName">The name of the scene that the player left (if known from a received packet), or null
    /// if no such name is known.</param>
    private void HandlePlayerLeaveScene(ushort id, bool disconnected, bool timeout = false, string? sceneName = null) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Handling player leave scene (dc: {disconnected}) for ID {id}, but player is not in mapping");
            return;
        }

        sceneName ??= playerData.CurrentScene;
        // (coop, 0.7) the left room's clips still to be repeated to this player would go to its new room's bodies
        _netServer.GetUpdateManagerForClient(id)?.ClearAnimationRepeats();

        if (!disconnected && sceneName.Length == 0) {
            Logger.Warn($"Handling player leave scene for ID {id}, but there was no last scene registered");
            return;
        }

        Logger.Info($"Handling player leave scene (dc: {disconnected}) for ID {id}, left scene: {sceneName}");

        // If the current scene of the player is the one being left, we can set it to an empty string
        // It can happen that enter scene data arrives earlier than the leave scene packet, in which case this will
        // not be true, and we don't want to set the current scene (which is now already something else) to empty
        if (playerData.CurrentScene == sceneName) {
            playerData.CurrentScene = "";
        }

        var username = playerData.Username;

        // Keep track of whether the scene that the player has left is now empty, (coop, 0.7.4) of living players
        var isSceneNowEmpty = true;
        var scenePlayers = new List<KeyValuePair<ushort, ServerPlayerData>>();
        foreach (var pair in _playerData) {
            if (pair.Key != id && pair.Value.CurrentScene == sceneName) {
                isSceneNowEmpty = isSceneNowEmpty && pair.Value.Dead && RoomRunner.PassesOver();
                scenePlayers.Add(pair);
            }
        }

        if (FullSynchronisation && playerData.IsSceneHost && scenePlayers.Count > 0) {
            PassRoomOn(playerData, sceneName);
        }

        foreach (var pair in scenePlayers) {
            Logger.Info($"Sending leave scene packet to {pair.Key}");
            var updateManager = _netServer.GetUpdateManagerForClient(pair.Key);
            updateManager?.EndMoveRepeats(id);
            if (disconnected) {
                updateManager?.AddPlayerDisconnectData(id, username, timeout);
            } else if (!playerData.Dead) {
                updateManager?.AddPlayerLeaveSceneData(id, sceneName);
            }
        }

        if (FullSynchronisation) {
            // In case there were no other players to make scene host, we still need to reset the leaving
            // player's status of scene host
            playerData.IsSceneHost = false;

            // If the scene is now empty, we can remove all data from stored entities in that scene
            if (isSceneNowEmpty) {
                ForgetEntities(sceneName);
            }
        }

        if (disconnected) {
            // Now remove the client from the player data mapping
            _playerData.TryRemove(id, out _);
        }
    }

    /// <summary>
    /// Process a disconnect for the player with the given ID.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="timeout">Whether this player timed out or disconnected normally.</param>
    private void ProcessPlayerDisconnect(ushort id, bool timeout = false) {
        _joinSaves.TryRemove(id, out _);

        if (!timeout) {
            // If this isn't a timeout, then we need to propagate this packet to the NetServer
            _netServer.OnClientDisconnect(id);
        }

        if (!_playerData.TryGetValue(id, out var playerData)) {
            return;
        }

        var username = playerData.Username;

        foreach (var idPlayerDataPair in _playerData) {
            if (idPlayerDataPair.Key == id) {
                continue;
            }

            _netServer.GetUpdateManagerForClient(idPlayerDataPair.Key)?.AddPlayerDisconnectData(
                id,
                username,
                timeout
            );
        }

        HandlePlayerLeaveScene(id, true, timeout);

        // Now remove the client from the player data mapping
        _playerData.TryRemove(id, out _);

        try {
            PlayerDisconnectEvent?.Invoke(playerData);
        } catch (Exception e) {
            Logger.Error($"Exception thrown while invoking PlayerDisconnect event:\n{e}");
        }
    }

    /// <summary>
    /// Callback method for when a player dies. 
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    private void OnPlayerDeath(ushort id) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received PlayerDeath data, but player with ID {id} is not in mapping");
            return;
        }

        Logger.Info($"Received PlayerDeath data from ({id}, {playerData.Username})");

        if (ServerSaveData.IsSteelSoul()) {
            // We are running a Steel Soul save file, so we wipe the player-specific data for the player
            lock (ServerSaveData) {
                ServerSaveData.PlayerSaveData.Remove(playerData.AuthKey);
            }

            Logger.Info("  Wiped player save data (Steel Soul)");
        }

        if (FullSynchronisation && playerData.IsSceneHost) {
            var sceneName = playerData.CurrentScene;
            var scenePlayers = new List<KeyValuePair<ushort, ServerPlayerData>>();
            foreach (var pair in _playerData) {
                if (pair.Key != id && pair.Value.CurrentScene == sceneName) {
                    scenePlayers.Add(pair);
                }
            }

            if (scenePlayers.Count > 0) {
                var epoch = GetNextSceneHostEpoch(sceneName);
                var newHostPair = scenePlayers[0];
                newHostPair.Value.IsSceneHost = true;
                playerData.IsSceneHost = false;
                playerData.LastHostedScene = sceneName;

                Logger.Info(
                    $"Player {id} ({playerData.Username}) died. Host transferred to {newHostPair.Key} ({newHostPair.Value.Username}) in scene {sceneName} (epoch {epoch})"
                );

                foreach (var pair in scenePlayers) {
                    var updateManager = _netServer.GetUpdateManagerForClient(pair.Key);
                    var isNewHost = (pair.Key == newHostPair.Key);
                    updateManager?.SetSceneHostTransfer(sceneName, epoch, demote: !isNewHost);
                }
            }
        }

        SendDataInSameScene(
            id,
            playerData.CurrentScene,
            otherId => { _netServer.GetUpdateManagerForClient(otherId)?.AddPlayerDeathData(id); }
        );
    }

    /// <summary>
    /// Try to update the team for the player with the given ID.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="team">The team to change the player to.</param>
    /// <param name="reason">The reason if the team could not be updated, otherwise null.</param>
    /// <returns>True if the player's team was updated, false otherwise.</returns>
    public bool TryUpdatePlayerTeam(ushort id, Team team, [MaybeNullWhen(true)] out string reason) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received PlayerTeamUpdate data, but player with ID {id} is not in mapping");

            reason = "Could not find player";
            return false;
        }

        Logger.Info($"Received PlayerTeamUpdate data from ({id}, {playerData.Username}) for team: {team}");

        if (!ServerSettings.TeamsEnabled) {
            Logger.Info("  Teams are not enabled, won't update team");

            reason = "Unable to change team";
            return false;
        }

        if (playerData.Team == team) {
            Logger.Info("  Team is the same as current, won't update team");

            reason = "Already in team";
            return false;
        }

        // Update the team in the player data
        playerData.Team = team;

        // Broadcast the packet to all players except the player we received the update from
        foreach (var playerId in _playerData.Keys) {
            if (id == playerId) {
                _netServer.GetUpdateManagerForClient(playerId)?.AddPlayerSettingUpdateData(team: team);
                continue;
            }

            _netServer.GetUpdateManagerForClient(playerId)?.AddOtherPlayerSettingUpdateData(
                id,
                team: team
            );
        }

        PlayerTeamChangedEvent?.Invoke(playerData, team);

        reason = null;
        return true;
    }

    /// <summary>
    /// Try to update the skin for the player with the given ID.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="skinId">The ID of the skin to change the player to.</param>
    /// <param name="reason">The reason if the skin could not be updated, otherwise null.</param>
    /// <returns>True if the player's team was updated, false otherwise.</returns>
    public bool TryUpdatePlayerSkin(ushort id, byte skinId, [MaybeNullWhen(true)] out string reason) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Warn($"Received PlayerSkinUpdate data, but player with ID {id} is not in mapping");

            reason = "Could not find player";
            return false;
        }

        Logger.Info($"Received PlayerSkinUpdate data from ({id}, {playerData.Username}) for skin ID: {skinId}");

        if (!ServerSettings.AllowSkins) {
            Logger.Info("  Skins are not allowed, won't update skin");

            reason = "Unable to change skin";
            return false;
        }

        if (playerData.SkinId == skinId) {
            Logger.Info("  Skins is the same as current, won't update skin");

            reason = "Skin is already in use";
            return false;
        }

        // Update the skin ID in the player data
        playerData.SkinId = skinId;

        foreach (var idPlayerDataPair in _playerData) {
            var otherId = idPlayerDataPair.Key;

            if (otherId == id) {
                _netServer.GetUpdateManagerForClient(id)?.AddPlayerSettingUpdateData(skinId: skinId);
                continue;
            }

            var otherPd = idPlayerDataPair.Value;

            // Skip sending skin to players not in the same scene
            if (!string.Equals(otherPd.CurrentScene, playerData.CurrentScene)) {
                continue;
            }

            _netServer.GetUpdateManagerForClient(otherId)?.AddOtherPlayerSettingUpdateData(id, skinId: skinId);
        }

        reason = null;
        return true;
    }

    /// <summary>
    /// Callback method for when the server is shut down.
    /// </summary>
    private void OnServerShutdown() {
        // Clear all existing player data
        _playerData.Clear();

        try {
            ServerShutdownEvent?.Invoke();
        } catch (Exception e) {
            Logger.Error($"Exception thrown while invoking ServerShutdown event:\n{e}");
        }
    }

    /// <summary>
    /// Handle a login request for a client that has invalid addons.
    /// </summary>
    /// <param name="serverInfo">The server info instance to send to the client containing the invalid addons
    /// result.</param>
    private void HandleInvalidLoginAddons(ServerInfo serverInfo) {
        serverInfo.ConnectionResult = ServerConnectionResult.InvalidAddons;
        serverInfo.AddonData.AddRange(AddonManager.GetNetworkedAddonData());
    }

    /// <summary>
    /// co-op: refuse a client whose co-op add-on (BossRule, whose version is the co-op zip's) or game has another
    /// version than the server's, and say so on both sides (<see cref="JoinVersions"/>). Synced values travel as
    /// positions in a list built into the mod, so a friend on another zip would write into the wrong flags of the
    /// shared save. A client or server without BossRule is left to the add-on check.
    /// </summary>
    /// <param name="clientInfo">The client's info, its networked addons and its game's version among them.</param>
    /// <param name="serverInfo">The server info to set the rejection on.</param>
    /// <returns>True if the client was refused.</returns>
    private bool RefuseOtherCoopVersion(ClientInfo clientInfo, ServerInfo serverInfo) {
        var addons = AddonManager.GetNetworkedAddonData();
        var refusal = JoinVersions.Refusal(
            entry => (
                entry == JoinVersions.Game ? OwnGameVersion : addons.Find(addon => addon.Identifier == entry)?.Version,
                clientInfo.AddonData!.Find(addon => addon.Identifier == entry)?.Version
            ),
            clientInfo.Username
        );
        if (refusal is not (var toFriend, var toPlayers)) {
            return false;
        }

        Logger.Info($"  {toPlayers} Rejected connection");

        serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
        serverInfo.ConnectionRejectedMessage = toFriend;
        BroadcastMessage(toPlayers);
        return true;
    }

    /// <summary>(coop) The version of the game this server runs in; null for a server of its own.</summary>
    protected virtual string? OwnGameVersion => null;

    /// <summary>(coop) The secret of this hosting's invite code; null for one without a code.</summary>
    protected string? InviteSecret { get; set; }

    /// <summary>
    /// (coop) Whether a joining player needs the invite code; the host's Steam friends, who can come by an invite, don't.
    /// </summary>
    /// <param name="uniqueIdentifier">The player's Steam ID, or IP address.</param>
    protected virtual bool NeedsCode(string uniqueIdentifier) => true;

    /// <summary>
    /// (coop) Refuse a client without the secret of this hosting's invite code (<see cref="InviteCode"/>). A search can
    /// find the lobby, so being in it isn't enough. The players in the game aren't told: a stranger could repeat it.
    /// </summary>
    /// <returns>True if the client was refused.</returns>
    private bool RefuseWithoutCode(ClientInfo clientInfo, string uniqueIdentifier, ServerInfo serverInfo) {
        var refusal = InviteCode.Refusal(
            InviteSecret,
            clientInfo.AddonData!.Find(addon => addon.Identifier == InviteCode.Entry)?.Version,
            () => NeedsCode(uniqueIdentifier)
        );
        if (refusal == null) {
            return false;
        }

        Logger.Info($"  Client doesn't have this game's invite code, rejected connection: {refusal}");

        serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
        serverInfo.ConnectionRejectedMessage = refusal;
        return true;
    }

    /// <summary>
    /// Method for handling a login request for a new client.
    /// </summary>
    /// <param name="netServerClient">The net server client that tries to connect.</param>
    /// <param name="clientInfo">The information from the client.</param>
    /// <param name="serverInfo">The server info instance to modify based on whether the client should be accepted
    /// or not.</param>
    private void OnConnectionRequest(NetServerClient netServerClient, ClientInfo clientInfo, ServerInfo serverInfo) {
        var clientDisplayString = netServerClient.TransportClient.ToDisplayString();
        Logger.Info($"Received connection request from {clientDisplayString}, username: {clientInfo.Username}");

        // Get the unique identifier (IP address for UDP, Steam ID for Steam clients)
        var uniqueIdentifier = netServerClient.TransportClient.GetUniqueIdentifier();

        // Check if the unique identifier is banned (supports both IPEndPoint and SteamID)
        if (_banList.IsIpBanned(uniqueIdentifier)) {
            var displayType = IPAddress.TryParse(uniqueIdentifier, out _) ? "IP" : "Steam ID";
            Logger.Debug($"  Client is banned from the server ({displayType}), rejected connection");

            serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
            serverInfo.ConnectionRejectedMessage = "Banned from the server";
            return;
        }

        if (_banList.Contains(clientInfo.AuthKey)) {
            Logger.Debug("  Client is banned from the server (AuthKey), rejected connection");

            serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
            serverInfo.ConnectionRejectedMessage = "Banned from the server";
            return;
        }

        if (_whiteList.IsEnabled) {
            if (!_whiteList.Contains(clientInfo.AuthKey)) {
                if (!_whiteList.IsPreListed(clientInfo.Username)) {
                    Logger.Debug("  Client is not whitelisted on the server, rejected connection");

                    serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
                    serverInfo.ConnectionRejectedMessage = "Not whitelisted on the server";
                    return;
                }

                Logger.Info("  Username was pre-listed, auth key has been added to whitelist");

                _whiteList.Add(clientInfo.AuthKey);
                _whiteList.RemovePreList(clientInfo.Username);
            }
        }

        // Check whether the username is valid
        if (clientInfo.Username.Length > MaxUsernameLength) {
            Logger.Debug("  Client has username that is too long, rejected connection");

            serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
            serverInfo.ConnectionRejectedMessage = "Invalid username";
            return;
        }

        foreach (var character in clientInfo.Username) {
            if (!char.IsLetterOrDigit(character)) {
                Logger.Debug("  Client has invalid characters in username, rejected connection");

                serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
                serverInfo.ConnectionRejectedMessage = "Invalid username";
                return;
            }
        }

        // If this is the same player reconnecting, clear the old session before we evaluate username collisions
        ReplaceExistingSessionIfPresent(netServerClient, clientInfo, uniqueIdentifier);

        // Check whether the username is not already in use
        foreach (var existingPlayerData in _playerData.Values) {
            if (existingPlayerData.Username.ToLower().Equals(clientInfo.Username.ToLower())) {
                Logger.Debug("  Client username is already in use, rejected connection");

                serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
                serverInfo.ConnectionRejectedMessage = "Username already in use";
                return;
            }
        }

        var addonData = clientInfo.AddonData;
        if (addonData == null) {
            Logger.Warn("  Addon data was null for client");

            serverInfo.ConnectionResult = ServerConnectionResult.RejectedOther;
            serverInfo.ConnectionRejectedMessage = "Internal error";
            return;
        }

        if (RefuseWithoutCode(clientInfo, uniqueIdentifier, serverInfo) ||
            RefuseOtherCoopVersion(clientInfo, serverInfo)) {
            return;
        }

        // (coop) checked above, and no add-ons
        addonData.RemoveAll(addon => addon.Identifier is JoinVersions.Game or InviteCode.Entry);

        // Construct a string that contains all addons and respective versions by mapping the items in the addon data
        var addonStringList = string.Join(", ", addonData.Select(addon => $"{addon.Identifier} v{addon.Version}"));
        Logger.Info($"  Client tries to connect with following addons: {addonStringList}");

        // If there is a mismatch between the number of networked addons of the client and the server,
        // we can immediately invalidate the request
        if (addonData.Count != AddonManager.GetNetworkedAddonData().Count) {
            Logger.Debug("  Client addons are invalid, rejected connection");

            HandleInvalidLoginAddons(serverInfo);
            return;
        }

        // Create a byte list denoting the order of the addons on the server
        var addonOrder = new List<byte>();

        foreach (var addon in addonData) {
            // Check and retrieve the server addon with the same name and version
            if (!AddonManager.TryGetNetworkedAddon(
                    addon.Identifier,
                    addon.Version,
                    out var correspondingServerAddon
                )) {
                Logger.Debug("  Client addons are invalid, rejected connection");

                // There was no corresponding server addon, so we send a login response with an invalid status
                // and the addon data that is present on the server, so the client knows what is invalid
                HandleInvalidLoginAddons(serverInfo);
                return;
            }

            if (!correspondingServerAddon.Id.HasValue) {
                continue;
            }

            // If the addon is also present on the server, we append the addon order with the correct index
            addonOrder.Add(correspondingServerAddon.Id.Value);
        }

        Logger.Debug("  Accepting client connection, preparing server info");

        // Finally after all the checks, the client is accepted, and we note that in the server info
        serverInfo.ConnectionResult = ServerConnectionResult.Accepted;
        serverInfo.AddonOrder = addonOrder.ToArray();

        serverInfo.ServerSettingsUpdate = new ServerSettingsUpdate {
            ServerSettings = InternalServerSettings
        };

        serverInfo.FullSynchronisation = FullSynchronisation;
        serverInfo.RunId = _runId;

        var dress = serverInfo.Dress = DressColours.Pick(clientInfo.AuthKey, clientInfo.AuthKey == ServerSaveData.HostAuthKey,
            _dresses, _playerData.Values.Select(player => player.Dress).ToArray());

        // Construct the player info to send to the new client in the server info
        var playerInfo = new List<ServerInfo.PlayerInfo>();

        foreach (var idPlayerDataPair in _playerData) {
            var otherId = idPlayerDataPair.Key;
            if (otherId == netServerClient.Id) {
                continue;
            }

            var otherPd = idPlayerDataPair.Value;

            playerInfo.Add(
                new ServerInfo.PlayerInfo {
                    Id = otherId,
                    Username = otherPd.Username,
                    Team = otherPd.Team,
                    SkinId = otherPd.SkinId,
                    CrestType = otherPd.CrestType,
                    Dress = otherPd.Dress
                }
            );

            // Send to the other players that this client has just connected
            _netServer.GetUpdateManagerForClient(otherId)?.AddPlayerConnectData(
                netServerClient.Id,
                clientInfo.Username,
                dress
            );
        }

        serverInfo.PlayerInfos = playerInfo;

        ApplyHeldSaveUpdates(netServerClient.Id, clientInfo);
        lock (ServerSaveData) {
            AppliedNumbers(clientInfo.AuthKey).Joined();
        }

        var dead = false;
        if (FullSynchronisation) {
            // Obtain the save data for the connecting client and add it to the server info
            lock (ServerSaveData) {
                serverInfo.CurrentSave = ServerSaveData.GetCurrentSaveData(clientInfo.AuthKey);
                ServerSaveData.Names[clientInfo.AuthKey] = clientInfo.Username;
                AddMode(serverInfo.CurrentSave);
                dead = SteelSoul && ServerSaveData.Dead.Contains(clientInfo.AuthKey);
                _joinSaves[netServerClient.Id] = new Dictionary<ushort, byte[]>(serverInfo.CurrentSave.SaveData);
            }
        }

        // Create new player data and store it
        var playerData = new ServerPlayerData(
            netServerClient.Id,
            uniqueIdentifier,
            clientInfo.Username,
            clientInfo.AuthKey,
            _authorizedList
        ) { Dress = dress, Dead = dead };
        _playerData[netServerClient.Id] = playerData;

        try {
            PlayerConnectEvent?.Invoke(playerData);
        } catch (Exception e) {
            Logger.Error($"Exception thrown while invoking PlayerConnect event:\n{e}");
        }
    }

    /// <summary>
    /// If the connecting client matches an active player identity, disconnect the old session so the new
    /// transport can take over cleanly.
    /// </summary>
    /// <param name="netServerClient">The connecting net server client.</param>
    /// <param name="clientInfo">The connection info for the new session.</param>
    /// <param name="uniqueIdentifier">The transport-level unique identifier for the new session.</param>
    private void ReplaceExistingSessionIfPresent(
        NetServerClient netServerClient,
        ClientInfo clientInfo,
        string uniqueIdentifier
    ) {
        var existingPlayer = _playerData.Values.FirstOrDefault(playerData =>
            playerData.Id != netServerClient.Id
            && (string.Equals(playerData.UniqueClientIdentifier, uniqueIdentifier, StringComparison.OrdinalIgnoreCase)
                || string.Equals(playerData.AuthKey, clientInfo.AuthKey, StringComparison.OrdinalIgnoreCase))
        );

        if (existingPlayer is null)
            return;

        Logger.Warn(
            $"Replacing existing session for player '{existingPlayer.Username}' " +
            $"(ID {existingPlayer.Id}) with new connection from {uniqueIdentifier}"
        );

        ProcessPlayerDisconnect(existingPlayer.Id);
    }

    /// <summary>
    /// Callback method for when a client times out.
    /// </summary>
    /// <param name="id">The ID of the client.</param>
    private void OnClientTimeout(ushort id) {
        if (!_playerData.TryGetValue(id, out _)) {
            Logger.Debug($"Received timeout from unknown player with ID: {id}");
            return;
        }

        // Since the client has timed out, we can formally disconnect them
        ProcessPlayerDisconnect(id, true);
    }

    /// <summary>
    /// Execute a given action by passing the ID of each player that is in the same scene as the given
    /// scene name except for the source ID.
    /// </summary>
    /// <param name="sourceId">The ID of the source player.</param>
    /// <param name="sceneName">The name of the scene to send to.</param>
    /// <param name="dataAction">The action to execute with each ID.</param>
    private void SendDataInSameScene(ushort sourceId, string sceneName, Action<ushort> dataAction) {
        foreach (var idPlayerDataPair in _playerData) {
            // Skip sending to same ID
            if (idPlayerDataPair.Key == sourceId) {
                continue;
            }

            var otherPd = idPlayerDataPair.Value;

            // Skip sending to players not in the same scene
            if (!string.Equals(otherPd.CurrentScene, sceneName)) {
                continue;
            }

            dataAction(idPlayerDataPair.Key);
        }
    }

    /// <summary>
    /// Try and process a given message by a given command sender as a command.
    /// </summary>
    /// <param name="commandSender">The command sender that sent the message.</param>
    /// <param name="message">The message that was sent.</param>
    /// <returns>true if the message was processed as a command, false otherwise.</returns>
    public bool TryProcessCommand(ICommandSender commandSender, string message) {
        return CommandManager.ProcessCommand(commandSender, message);
    }

    /// <summary>
    /// Callback method for when a chat message is received from a player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="chatMessage">The ChatMessage packet data.</param>
    private void OnChatMessage(ushort id, ChatMessage chatMessage) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Debug($"Could not process chat message from unknown player ID: {id}");
            return;
        }

        // A client's text, cleaned so it cannot start a line of its own in the host's log (a fake /bug mark)
        Logger.Info($"Chat from ({id}, {playerData.Username}): \"{BugMark.Clean(chatMessage.Message, int.MaxValue)}\"");

        if (TryProcessCommand(
                new PlayerCommandSender(
                    _authorizedList.Contains(playerData.AuthKey),
                    id,
                    _netServer.GetUpdateManagerForClient(id)
                ),
                chatMessage.Message
            )) {
            Logger.Debug("Chat message was processed as command");
            return;
        }

        var playerChatEvent = new PlayerChatEvent(playerData, chatMessage.Message);

        try {
            PlayerChatEvent?.Invoke(playerChatEvent);
        } catch (Exception e) {
            Logger.Error($"Exception thrown while invoking PlayerChat event:\n{e}");
        }

        // If the event has been cancelled, we don't proceed with sending the chat message to other players
        if (playerChatEvent.Cancelled) {
            return;
        }

        var messages = playerChatEvent.Message.Split('\n');
        foreach (var message in messages) {
            var formattedMsg = $"[{playerData.Username}]: {message}";

            foreach (var idPlayerDataPair in _playerData) {
                _netServer.GetUpdateManagerForClient(idPlayerDataPair.Key)?.AddChatMessage(formattedMsg);
            }
        }
    }

    /// <summary>
    /// Callback method for when a server settings update is received from a player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="serverSettingsUpdate">The <see cref="ServerSettingsUpdate"/> packet data.</param>
    private void OnServerSettingsUpdate(ushort id, ServerSettingsUpdate serverSettingsUpdate) {
        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Debug($"Could not process server settings update from unknown player ID: {id}");
            return;
        }

        Logger.Info($"Received server settings update from ({id}, {playerData.Username})");

        if (!playerData.IsAuthorized) {
            Logger.Info("  Player is not authorized");

            SendMessage(id, "You are not authorized to change server settings");
            _netServer.GetUpdateManagerForClient(id)?.UpdateServerSettings(InternalServerSettings);

            return;
        }

        InternalServerSettings.SetAllProperties(serverSettingsUpdate.ServerSettings);
        OnUpdateServerSettings();
    }

    /// <summary>
    /// Callback method for when a player setting update is received from a player. This can include changes to their
    /// team, skin, etc.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="playerSettingUpdate">The <see cref="ServerPlayerSettingUpdate"/> packet data.</param>
    private void OnPlayerSettingUpdate(ushort id, ServerPlayerSettingUpdate playerSettingUpdate) {
        if (playerSettingUpdate.UpdateTypes.Contains(PlayerSettingUpdateType.Team)) {
            if (TryUpdatePlayerTeam(id, playerSettingUpdate.Team, out var reason)) {
                SendMessage(id, $"Team changed to '{playerSettingUpdate.Team}'");
            } else {
                SendMessage(id, reason);
            }
        }

        if (playerSettingUpdate.UpdateTypes.Contains(PlayerSettingUpdateType.Skin)) {
            if (TryUpdatePlayerSkin(id, playerSettingUpdate.SkinId, out var reason)) {
                SendMessage(id, $"Skin ID changed to '{playerSettingUpdate.SkinId}'");
            } else {
                SendMessage(id, reason);
            }
        }

        if (playerSettingUpdate.UpdateTypes.Contains(PlayerSettingUpdateType.Crest)) {
            if (!_playerData.TryGetValue(id, out var playerData)) {
                Logger.Warn($"Received crest update, but player with ID {id} is not in mapping");
                return;
            }

            var crestType = playerSettingUpdate.CrestType;

            Logger.Info(
                $"Received crest update for player: ({id}, {playerData.Username}), from '{playerData.CrestType}' to '{crestType}'"
            );

            playerData.CrestType = crestType;

            foreach (var otherId in _playerData.Keys) {
                if (otherId == id) {
                    continue;
                }

                _netServer.GetUpdateManagerForClient(otherId)
                          ?.AddOtherPlayerSettingUpdateData(id, crestType: crestType);
            }
        }

        if (playerSettingUpdate.UpdateTypes.Contains(PlayerSettingUpdateType.Targetable)) {
            foreach (var otherId in _playerData.Keys) {
                if (otherId == id) {
                    continue;
                }

                _netServer.GetUpdateManagerForClient(otherId)
                          ?.AddOtherPlayerSettingUpdateData(id, targetable: playerSettingUpdate.Targetable);
            }
        }
    }

    /// <summary>
    /// A joined player enters their first room: send them the save values that changed since their join's save data
    /// was made. Updates sent while they were still connecting were dropped (the server's before it registers a
    /// client, the game's own before it has taken in its connection), so an item or world object another player
    /// changed while they joined stayed missing for them.
    /// </summary>
    /// <param name="playerData">The player's data.</param>
    private void SendChangesSinceJoin(ServerPlayerData playerData) {
        var id = playerData.Id;
        if (!_joinSaves.TryRemove(id, out var sent)) {
            return;
        }

        List<KeyValuePair<ushort, byte[]>> changed;
        lock (ServerSaveData) {
            changed = ServerSaveData.GetCurrentSaveData(playerData.AuthKey).SaveData
                .Where(pair => !sent.TryGetValue(pair.Key, out var value) || !value.SequenceEqual(pair.Value))
                .ToList();
        }

        var updateManager = _netServer.GetUpdateManagerForClient(id);
        foreach (var (index, value) in changed) {
            updateManager?.SetSaveUpdate(index, value);
        }

        Logger.Info($"Sent {changed.Count} save values that changed while player {id} joined");

        SendCarriers(playerData);
        lock (_toldResets) {
            if (DeliveryResetLines.Count > 0 && _toldResets.Add(playerData.AuthKey)) {
                foreach (var line in DeliveryResetLines) {
                    SendMessage(id, line);
                }
            }
        }
    }

    /// <summary>
    /// (coop, 0.3.22) Who carries each delivery, at a join: the joining player gets the other players' own delivery
    /// items, and they get the joining player's, as forwarded entries (DeliveryCarrier).
    /// </summary>
    private void SendCarriers(ServerPlayerData joiner) {
        if (DeliveryCarrier.OwnEntries().Count == 0) {
            return;
        }

        lock (ServerSaveData) {
            if (!ServerSaveData.CarriedApart(out var index)) {
                return;
            }

            var joinerTags = ServerSaveData.CarrierTags(joiner.AuthKey, joiner.Username);
            var joinerUpdates = _netServer.GetUpdateManagerForClient(joiner.Id);
            foreach (var other in _playerData.Values) {
                if (other.Id == joiner.Id) {
                    continue;
                }

                if (ServerSaveData.CarrierTags(other.AuthKey, other.Username) is { } tags) {
                    joinerUpdates?.SetSaveUpdate(index, tags);
                }

                if (joinerTags != null) {
                    _netServer.GetUpdateManagerForClient(other.Id)?.SetSaveUpdate(index, joinerTags);
                }
            }
        }
    }

    /// <summary>
    /// Callback method for when a save update is received from a player.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="packet">The SaveUpdate packet data.</param>
    protected virtual void OnSaveUpdate(ushort id, SaveUpdate packet) {
        if (!FullSynchronisation) {
            return;
        }

        if (!_playerData.TryGetValue(id, out var playerData)) {
            Logger.Debug($"Could not process save update from unknown player ID: {id}");
            return;
        }

        // Each number once: a held update coming again with a rejoin, or one resent on UDP, is not applied twice
        lock (ServerSaveData) {
            if (!AppliedNumbers(playerData.AuthKey).TryAdd(packet.Number)) {
                Logger.Info($"Save update {packet.Number} from ({id}, {playerData.Username}) was applied before");
                return;
            }
        }

        // (coop, 0.7.4) one dead for good only watches: nothing their game does on its own changes the save
        var number = playerData.Dead
            ? 0
            : ApplySaveUpdate(id, playerData.Username, playerData.AuthKey, playerData.IsSceneHost, packet);
        // (coop, 0.4 World A) the writer's answer: its write's place in the order, or 0 (SaveOrder)
        _netServer.GetUpdateManagerForClient(id)?.SetSaveUpdate(packet.SaveDataIndex, [], number: number, own: true);
    }

    /// <summary>
    /// The numbers of the save updates applied from the player with this auth key in this server run, kept over
    /// disconnects. Call under the ServerSaveData lock.
    /// </summary>
    private AppliedSaveNumbers AppliedNumbers(string authKey) {
        if (!_appliedSaveNumbers.TryGetValue(authKey, out var applied)) {
            applied = new AppliedSaveNumbers();
            _appliedSaveNumbers[authKey] = applied;
        }

        return applied;
    }

    /// <summary>
    /// The save updates a rejoining player's game sent to this server run before its connection dropped: those the
    /// server never got are applied now, before the join's save data is made, so the player's last changes come back
    /// with the join and reach the other players. Without this, a friend's changes in the seconds before a Wi-Fi drop
    /// were lost, and the join's older values replaced them in the friend's game.
    /// </summary>
    /// <param name="id">The ID of the joining player.</param>
    /// <param name="clientInfo">The joining player's client info.</param>
    private void ApplyHeldSaveUpdates(ushort id, ClientInfo clientInfo) {
        if (!FullSynchronisation || clientInfo.Held is not { } held || held.RunId != _runId) {
            return;
        }

        var applied = 0;
        foreach (var update in held.Updates) {
            lock (ServerSaveData) {
                if (!AppliedNumbers(clientInfo.AuthKey).TryAdd(update.Number)) {
                    continue;
                }
            }

            // The player's game checked the scene host rule when it first sent the update
            ApplySaveUpdate(id, clientInfo.Username, clientInfo.AuthKey, true, update);
            applied++;
        }

        Logger.Info($"Applied {applied} of the {held.Updates.Count} save updates player {id} held from before a drop");
    }

    /// <summary>
    /// Store a player's save update and pass it on to the other players.
    /// </summary>
    /// <param name="id">The ID of the player.</param>
    /// <param name="username">The player's name.</param>
    /// <param name="authKey">The player's auth key.</param>
    /// <param name="sceneHost">Whether the player may send updates that need the scene host.</param>
    /// <param name="packet">The SaveUpdate packet data.</param>
    /// <returns>(coop, 0.4 World A) The kept write's place in the server's order of shared writes, or 0.</returns>
    private ulong ApplySaveUpdate(ushort id, string username, string authKey, bool sceneHost, SaveUpdate packet) {
        Logger.Info($"Save update from ({id}, {username}), index: {packet.SaveDataIndex}");

        // Find the properties for syncing this save update, based on whether it is a geo rock, player data or 
        // persistent bool/int item
        SaveDataMapping.VarProperties varProps;
        string? pdVarName = null;
        if (SaveDataMapping.Instance.GeoRockIndices.TryGetValue(packet.SaveDataIndex, out var persistentItemData)) {
            Logger.Debug($"  Found GeoRockData: {persistentItemData.Id}, {persistentItemData.SceneName}");

            if (!SaveDataMapping.Instance.GeoRockBools.TryGetValue(persistentItemData, out _)) {
                return 0;
            }

            varProps = new SaveDataMapping.VarProperties {
                Sync = true,
                SyncType = SaveDataMapping.SyncType.Server,
                IgnoreSceneHost = false
            };
        } else if (SaveDataMapping.Instance.PlayerDataIndices.TryGetValue(packet.SaveDataIndex, out pdVarName)) {
            Logger.Debug($"  Found PlayerData: {pdVarName}");

            if (!SaveDataMapping.Instance.PlayerDataVarProperties.TryGetValue(pdVarName, out varProps)) {
                return 0;
            }
        } else if (SaveDataMapping.Instance.PersistentBoolIndices.TryGetValue(
                       packet.SaveDataIndex,
                       out persistentItemData
                   )
                  ) {
            Logger.Debug($"  Found PersistentBoolData: {persistentItemData.Id}, {persistentItemData.SceneName}");

            if (!SaveDataMapping.Instance.PersistentBoolVarProperties.TryGetValue(persistentItemData, out varProps)) {
                return 0;
            }
        } else if (SaveDataMapping.Instance.PersistentIntIndices.TryGetValue(
                       packet.SaveDataIndex,
                       out persistentItemData
                   )
                  ) {
            Logger.Debug($"  Found PersistentIntData: {persistentItemData.Id}, {persistentItemData.SceneName}");

            if (!SaveDataMapping.Instance.PersistentIntVarProperties.TryGetValue(persistentItemData, out varProps)) {
                return 0;
            }
        } else {
            Logger.Debug("  Could not find sync props for save update");
            return 0;
        }

        // (coop, 0.3.21) a game's semi-persistent reset (its death or bench rest) is every game's, scene host or not
        var reset = pdVarName == null && SemiPersistence.KindOf(packet.Value) == SemiPersistence.Reset;

        // Check whether this save update requires the player to be scene host and do the check for it
        if (!varProps.IgnoreSceneHost && !sceneHost && !reset) {
            Logger.Debug("  Player is not scene host, but should be for update, not broadcasting");
            return 0;
        }

        // Validate and normalize the packet value by decoding and re-encoding it
        var normalizedValue = ValidateAndNormalizeSaveData(packet.SaveDataIndex, packet.Value, pdVarName);
        if (normalizedValue == null) {
            Logger.Warn($"Save update value validation failed for index {packet.SaveDataIndex}, rejecting update");
            return 0;
        }

        packet.Value = normalizedValue;

        var shared = SaveSyncRules.IsShared(
            varProps.Kind,
            varProps.SyncType == SaveDataMapping.SyncType.Server,
            InternalServerSettings.ItemSharing
        );

        // (coop) A change of a one-of-a-kind action from a player other than the first to send one is refused, and
        // that player's game gets the server's value back, marked with the action (decision "The lock")
        if (packet.Claim.Length > 0 && RefusesSecondClaims() && ActionClaims.PutsBack(shared, pdVarName)) {
            lock (ServerSaveData) {
                if (!_actionClaims.Claim(packet.Claim, authKey, DateTime.UtcNow.Ticks / (double) TimeSpan.TicksPerSecond,
                        KeepsDoneQuests() ? ServerSaveData.StoredQuests() : null)) {
                    Logger.Info(
                        $"Refused save update {packet.SaveDataIndex} from ({id}, {username}): {packet.Claim} is another player's"
                    );
                    var store = shared ? ServerSaveData.GlobalSaveData : GetPlayerSaveData(authKey);
                    var serverValue = store.TryGetValue(packet.SaveDataIndex, out var stored) ? stored : null;
                    // (coop, 0.3.22) the shared Collectables go back with the player's own entries: a second hand-in's
                    // rosary set goes back too (the first player's game pays it, BossRule's QuestRewards)
                    if (shared && pdVarName == ServerSaveData.Collectables &&
                        ServerSaveData.CarriedApart(out var collectables) && collectables == packet.SaveDataIndex) {
                        serverValue = ServerSaveData.JoinedCollectables(GetPlayerSaveData(authKey));
                    }

                    // (coop, 0.7.4) a kill or a pickup's take goes back alone: the whole container could take a change still on
                    // its way with it
                    if (ActionClaims.GoesAlone(packet.Claim) && EncodeUtil.DecodeSaveDataValue(pdVarName!, packet.Value) is byte[] change) {
                        serverValue = ProjectionOps.Opposite(change) is { } opposite
                            ? EncodeUtil.EncodeSaveDataValue(opposite, pdVarName!)
                            : serverValue;
                    }

                    if (serverValue != null) {
                        _netServer.GetUpdateManagerForClient(id)?.SetSaveUpdate(
                            packet.SaveDataIndex, serverValue, packet.Claim
                        );
                    }

                    return 0;
                }
            }
        }

        // The game's save on the main thread reads this data while network updates write it
        lock (ServerSaveData) {
            if (pdVarName != null && ComplexFieldSpecs.All.TryGetValue(pdVarName, out var spec)) {
                var store = shared ? ServerSaveData.GlobalSaveData : GetPlayerSaveData(authKey);
                MergeComplexUpdate(id, username, authKey, packet, pdVarName, spec, store, shared);
            } else if (!shared) {
                Logger.Debug("  Value is per player");

                // (0.7.1 hits) a per-player value is always sent whole; the player's game takes the newer one as sent
                if (!AppliedNumbers(authKey).TakesWhole(packet.SaveDataIndex, packet.Number)) {
                    Logger.Info($"  Save update {packet.Number} is older than the stored one, not stored");
                    return 0;
                }

                var playerSaveData = GetPlayerSaveData(authKey);

                Logger.Debug("  Storing player data");

                if (pdVarName == Loadout.FieldName) HoldLoadout(authKey, playerSaveData, packet.SaveDataIndex);

                if (reset) {
                    playerSaveData.Remove(packet.SaveDataIndex);
                } else {
                    playerSaveData[packet.SaveDataIndex] = packet.Value;
                }
            } else {
                // (0.7.2 joins) nor does a shared whole value, for everyone: a lost older one, sent again, took the
                // newer one's place in every other game and in the save
                if (!varProps.Additive && IsOlderShared(authKey, packet)) {
                    Logger.Info($"  Shared save update {packet.Number} is older than the stored one, not stored");
                    return 0;
                }

                if (varProps.Additive) {
                    if (pdVarName == null) {
                        Logger.Debug("  Cannot decode value, name for variable is null");
                        return 0;
                    }

                    object? decodedCurrentValue = null;
                    var decodedDeltaValue = EncodeUtil.DecodeSaveDataValue(pdVarName, packet.Value);

                    if (!ServerSaveData.GlobalSaveData.TryGetValue(packet.SaveDataIndex, out var currentValue)) {
                        Logger.Debug($"No current value is stored in the global save data for: {pdVarName}");

                        if (varProps.InitialValue != null) {
                            Logger.Debug($"  Taking initial value: {varProps.InitialValue}");
                            decodedCurrentValue = varProps.InitialValue;
                        } else {
                            Logger.Debug("  No initial value defined, using delta as absolute");
                            packet.Value = EncodeUtil.EncodeSaveDataValue(decodedDeltaValue, pdVarName);
                        }
                    } else {
                        decodedCurrentValue = EncodeUtil.DecodeSaveDataValue(pdVarName, currentValue);
                    }

                    if (decodedCurrentValue != null) {
                        object? decodedNewValue;

                        if (decodedCurrentValue is int decodedCurrentInt && decodedDeltaValue is int decodedDeltaInt) {
                            decodedNewValue = decodedCurrentInt + decodedDeltaInt;
                        } else if (decodedCurrentValue is List<string> decodedCurrentStringList &&
                                   decodedDeltaValue is IEnumerable<string> decodedDeltaStringEnum) {
                            // Loop over the delta list and add only non-duplicates
                            foreach (var str in decodedDeltaStringEnum) {
                                if (!decodedCurrentStringList.Contains(str)) {
                                    decodedCurrentStringList.Add(str);
                                }
                            }

                            decodedNewValue = decodedCurrentStringList;
                        } else if (decodedCurrentValue is HashSet<string> decodedCurrentSet &&
                                   decodedDeltaValue is IEnumerable<string> decodedDeltaEnum) {
                            // Loop over the delta list and add to the HashSet
                            foreach (var str in decodedDeltaEnum) {
                                decodedCurrentSet.Add(str);
                            }

                            decodedNewValue = decodedCurrentSet;
                        } else {
                            Logger.Debug($"  Type of decoded values did not match: {decodedCurrentValue.GetType()}");
                            return 0;
                        }

                        packet.Value = EncodeUtil.EncodeSaveDataValue(decodedNewValue, pdVarName);
                    }
                }

                Logger.Debug("  SyncType is Server, broadcasting save update");

                // (coop) a reset value is dropped: a later join must not bring it back
                if (reset) {
                    ServerSaveData.GlobalSaveData.Remove(packet.SaveDataIndex);
                } else {
                    ServerSaveData.GlobalSaveData[packet.SaveDataIndex] = packet.Value;
                }

                // (coop, 0.4 World A) a whole value's place in the one order, the server's arrival (an added value is
                // the server's sum, sent to every game, so it needs none)
                var number = varProps.Additive || reset ? 0UL : ++_saveOrder;
                foreach (var idPlayerDataPair in _playerData) {
                    var otherId = idPlayerDataPair.Key;
                    // For additive properties, it might happen (due to race conditions) that the resulting value needs to
                    // be sent to the sender of this packet as well
                    if (id == otherId && !varProps.Additive) {
                        continue;
                    }

                    _netServer.GetUpdateManagerForClient(otherId)?.SetSaveUpdate(packet.SaveDataIndex, packet.Value, number: number);
                }

                return number;
            }
        }

        return 0;
    }

    /// <summary>
    /// (0.7.1 hits) A friend's new loadout goes to disk only once the host's game has what the friend sent before it (a
    /// spent Memory Locket): the host's game gets a number behind those changes and answers with it (LoadoutHolds).
    /// </summary>
    private void HoldLoadout(string authKey, Dictionary<ushort, byte[]> store, ushort index) {
        var host = _playerData.Values.FirstOrDefault(p => p.AuthKey == ServerSaveData.HostAuthKey);
        if (host == null || authKey == host.AuthKey) return;
        var number = ServerSaveData.Loadouts.Hold(authKey, store.TryGetValue(index, out var before) ? before : null);
        _netServer.GetUpdateManagerForClient(host.Id)?.SetSaveUpdate(index, BitConverter.GetBytes(number));
    }

    /// <summary>
    /// (coop) Whether a second player's changes of a one-of-a-kind action are refused (decision "The lock").
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool RefusesSecondClaims() => true;

    /// <summary>
    /// (0.7.4) Whether a done quest stays its first finisher's, not for a minute only (ActionClaims.Claim).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool KeepsDoneQuests() => true;

    /// <summary>
    /// (0.7.2 joins) Whether a shared value sent whole is older than the last one stored from the same player: part is
    /// the entry and member of an item list. Call under the ServerSaveData lock.
    /// </summary>
    private bool IsOlderShared(string authKey, SaveUpdate packet, string part = "") =>
        RefusesOlderShared() && !AppliedNumbers(authKey).TakesWhole(packet.SaveDataIndex, packet.Number, part);

    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static bool RefusesOlderShared() => true;

    /// <summary>
    /// The stored per-player save data of the player with the given auth key, created when there is none yet.
    /// </summary>
    private Dictionary<ushort, byte[]> GetPlayerSaveData(string authKey) {
        if (!ServerSaveData.PlayerSaveData.TryGetValue(authKey, out var playerSaveData)) {
            Logger.Debug("  No PlayerSaveData for player yet, creating one");
            playerSaveData = new Dictionary<ushort, byte[]>();
            ServerSaveData.PlayerSaveData[authKey] = playerSaveData;
        }

        return playerSaveData;
    }

    /// <summary>
    /// Merge an item container update into the stored snapshot and, when the container is shared, forward the update
    /// to the other players.
    /// </summary>
    /// <param name="id">The ID of the player that sent the update.</param>
    /// <param name="username">The name of the player that sent the update.</param>
    /// <param name="authKey">The auth key of the player that sent the update.</param>
    /// <param name="packet">The update.</param>
    /// <param name="name">The name of the container field.</param>
    /// <param name="spec">The container's shared members.</param>
    /// <param name="store">The save data that holds the snapshot: global, or the player's own.</param>
    /// <param name="shared">Whether the container is shared.</param>
    private void MergeComplexUpdate(
        ushort id,
        string username,
        string authKey,
        SaveUpdate packet,
        string name,
        ComplexFieldSpec spec,
        Dictionary<ushort, byte[]> store,
        bool shared
    ) {
        // (coop, 0.3.22) the delivery items in the shared Collectables are each carrier's own (DeliveryCarrier)
        if (shared && name == ServerSaveData.Collectables && DeliveryCarrier.OwnEntries() is { Count: > 0 } ownNames) {
            MergeCarriedUpdate(id, username, authKey, packet, spec, store, ownNames);
            return;
        }

        try {
            var stored = store.TryGetValue(packet.SaveDataIndex, out var value)
                ? EncodeUtil.DecodeSaveDataValue(name, value) as byte[]
                : null;
            var update = (byte[]) EncodeUtil.DecodeSaveDataValue(name, packet.Value)!;
            if (shared) {
                var newer = ProjectionOps.WithoutOlder(update, spec, c => !IsOlderShared(authKey, packet, $"{c.Entry}/{c.Member}"));
                if (newer != update) {
                    update = newer;
                    packet.Value = EncodeUtil.EncodeSaveDataValue(update, name);
                }
            }

            // (0.7.1 hits) a player's own list comes as new totals: an older one, sent again, never replaces a newer one
            var numbers = shared ? null : AppliedNumbers(authKey);
            var merged = ProjectionOps.MergeIntoSnapshot(
                stored is { Length: > 0 } ? stored : null, update, spec,
                c => numbers == null || numbers.TakesWhole(packet.SaveDataIndex, packet.Number, $"{c.Entry}/{c.Member}")
            );
            store[packet.SaveDataIndex] = EncodeUtil.EncodeSaveDataValue(merged, name);
        } catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException) {
            Logger.Warn($"Could not merge item container update ({name}): {e.Message}");
            return;
        }

        if (!shared) {
            return;
        }

        foreach (var otherId in _playerData.Keys) {
            if (otherId != id) {
                _netServer.GetUpdateManagerForClient(otherId)?.SetSaveUpdate(packet.SaveDataIndex, packet.Value);
            }
        }
    }

    /// <summary>
    /// (coop, 0.3.22) A shared Collectables update, split: its delivery items are merged into the sender's own store
    /// and the sender's own items are forwarded to the other players as "item@player", which their games keep aside;
    /// the rest is merged into the global snapshot and forwarded as before.
    /// </summary>
    private void MergeCarriedUpdate(
        ushort id,
        string username,
        string authKey,
        SaveUpdate packet,
        ComplexFieldSpec spec,
        Dictionary<ushort, byte[]> global,
        ICollection<string> ownNames
    ) {
        var index = packet.SaveDataIndex;
        byte[]? sharedUpdate = null;
        byte[]? tags = null;
        try {
            var (absolute, changes) = ProjectionOps.Decode((byte[]) EncodeUtil.DecodeSaveDataValue(
                ServerSaveData.Collectables, packet.Value)!);
            var (sharedChanges, own) = DeliveryCarrier.Split(changes, ownNames);
            if (sharedChanges.Count > 0) {
                var update = ProjectionOps.Encode(absolute, sharedChanges);
                global[index] = ServerSaveData.Encode(
                    ProjectionOps.MergeIntoSnapshot(ServerSaveData.Stored(global, index), update, spec));
                sharedUpdate = ServerSaveData.Encode(update);
            }

            if (own.Count > 0) {
                var playerStore = GetPlayerSaveData(authKey);
                playerStore[index] = ServerSaveData.Encode(ProjectionOps.MergeIntoSnapshot(
                    ServerSaveData.Stored(playerStore, index), ProjectionOps.Encode(absolute, own), spec));
                tags = ServerSaveData.CarrierTags(authKey, username);
            }
        } catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException) {
            Logger.Warn($"Could not merge item container update ({ServerSaveData.Collectables}): {e.Message}");
            return;
        }

        foreach (var otherId in _playerData.Keys) {
            if (otherId == id) {
                continue;
            }

            var updates = _netServer.GetUpdateManagerForClient(otherId);
            if (sharedUpdate != null) {
                updates?.SetSaveUpdate(index, sharedUpdate);
            }

            if (tags != null) {
                updates?.SetSaveUpdate(index, tags);
            }
        }
    }

    /// <summary>
    /// Validates and normalizes the incoming save data packet value by decoding and re-encoding it.
    /// </summary>
    /// <remarks>
    /// This sanitization step prevents server and client-side corruption by:
    /// <list type="bullet">
    /// <item>
    /// <description><b>Sanitization:</b> Decoding the byte payload against the expected schema/serializer type to ensure the data is well-formed.</description>
    /// </item>
    /// <item>
    /// <description><b>Normalization:</b> Re-encoding the parsed object to ensure a standardized binary layout before persisting or broadcasting.</description>
    /// </item>
    /// <item>
    /// <description><b>Fail-Safe Protection:</b> Catching serialization errors early so malformed inputs are discarded instead of corrupting save state files.</description>
    /// </item>
    /// </list>
    /// </remarks>
    /// <param name="index">The mapped save data index corresponding to the variable or persistent item.</param>
    /// <param name="value">The raw encoded byte array value received from the player.</param>
    /// <param name="pdVarName">The PlayerData variable name, or null if the index represents a persistent item.</param>
    /// <returns>A normalized byte array representing the validated value if successful; otherwise, <c>null</c>.</returns>
    private byte[]? ValidateAndNormalizeSaveData(ushort index, byte[] value, string? pdVarName) {
        try {
            if (pdVarName != null) {
                // PlayerData variable
                var decoded = EncodeUtil.DecodeSaveDataValue(pdVarName, value);
                return EncodeUtil.EncodeSaveDataValue(decoded, pdVarName);
            }

            // Persistent items (GeoRock, PersistentBool, PersistentInt)
            if (SaveDataMapping.Instance.GeoRockIndices.ContainsSecond(index)) {
                if (value.Length < 1) return null;
                return [value[0]];
            }

            // (coop, 0.3.21) a second byte, semi-persistent or reset, stays (SemiPersistence)
            if (SaveDataMapping.Instance.PersistentBoolIndices.ContainsSecond(index)) {
                if (value.Length < 1) return null;
                return SemiPersistence.Normalize((byte) (value[0] == 1 ? 1 : 0), value);
            }

            if (SaveDataMapping.Instance.PersistentIntIndices.ContainsSecond(index)) {
                if (value.Length < 1) return null;
                return SemiPersistence.Normalize(SemiPersistence.IntOf(value), value);
            }
        } catch (Exception e) {
            Logger.Warn($"Failed to validate and normalize save data for index {index}: {e}");
        }

        return null;
    }

    #endregion

    #region IServerManager methods

    /// <inheritdoc />
    public IServerPlayer? GetPlayer(ushort id) {
        return TryGetPlayer(id, out var player) ? player : null;
    }

    /// <inheritdoc />
    public bool TryGetPlayer(ushort id, [MaybeNullWhen(false)] out IServerPlayer player) {
        var found = _playerData.TryGetValue(id, out var playerData);
        player = playerData;

        return found;
    }

    /// <summary>
    /// Check whether a given string message is valid for sending over the network.
    /// </summary>
    /// <param name="message">The string message to check.</param>
    /// <exception cref="ArgumentException">Thrown if the message is null, exceeds the max length or contains
    /// invalid characters.</exception>
    private void CheckValidMessage(string message) {
        if (message == null) {
            throw new ArgumentException("Message cannot be null");
        }

        if (message.Length > ChatMessage.MaxMessageLength) {
            throw new ArgumentException($"Message length exceeds max length of {ChatMessage.MaxMessageLength}");
        }
    }

    /// <inheritdoc />
    public void SendMessage(ushort id, string message) {
        CheckValidMessage(message);

        var updateManager = _netServer.GetUpdateManagerForClient(id);

        // Break message up in parts denoted by newline
        var messages = message.Split('\n');
        foreach (var line in messages) {
            updateManager?.AddChatMessage(line);
        }
    }

    /// <inheritdoc />
    public void SendMessage(IServerPlayer player, string message) {
        if (player == null) {
            throw new ArgumentException("Player cannot be null");
        }

        SendMessage(player.Id, message);
    }

    /// <inheritdoc />
    public void BroadcastMessage(string message) {
        CheckValidMessage(message);

        foreach (var player in _playerData.Values) {
            SendMessage(player.Id, message);
        }
    }

    /// <inheritdoc />
    public void DisconnectPlayer(ushort id, DisconnectReason reason) {
        if (!_playerData.TryGetValue(id, out _)) {
            throw new ArgumentException("There is no player connected with the given ID");
        }

        InternalDisconnectPlayer(id, reason);
    }

    /// <inheritdoc />
    public void ApplyServerSettings(ServerSettings serverSettings) {
        if (serverSettings == null) {
            throw new ArgumentException("Cannot apply null ServerSettings", nameof(serverSettings));
        }

        // If these ServerSettings instances are equal in value, we can immediately return
        if (InternalServerSettings.Equals(serverSettings)) {
            return;
        }

        // Set all properties of the given instance and then call the OnUpdate method to network the changes
        InternalServerSettings.SetAllProperties(serverSettings);
        OnUpdateServerSettings();
    }

    /// <summary>
    /// Expose the set of registered server commands (aliases collapsed) for helpers like HelpCommand.
    /// </summary>
    public IEnumerable<IServerCommand> GetRegisteredCommands() {
        return CommandManager.GetRegisteredCommands();
    }

    #endregion
}
