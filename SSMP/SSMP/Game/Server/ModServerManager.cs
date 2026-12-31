using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using SSMP.Game.Command.Server;
using SSMP.Game.Settings;
using SSMP.Networking.Packet;
using SSMP.Networking.Server;
using SSMP.Networking.Transport.Common;
using SSMP.Networking.Transport.SteamP2P;
using SSMP.Networking.Transport.UDP;
using SSMP.Game.Server.Save;
using SSMP.Game.Client.Save;
using SSMP.Hooks;
using SSMP.Ui;
using SSMP.Util;

namespace SSMP.Game.Server;

/// <summary>
/// Specialization of <see cref="ServerManager"/> that adds handlers for the mod specific things.
/// </summary>
internal class ModServerManager : ServerManager {
    /// <summary>
    /// The UiManager instance for registering events for starting and stopping a server.
    /// </summary>
    private readonly UiManager _uiManager;

    /// <summary>
    /// The mod settings instance for retrieving the auth key of the local player to set player save data when
    /// hosting a server.
    /// </summary>
    private readonly ModSettings _modSettings;

    /// <summary>
    /// The settings command.
    /// </summary>
    private readonly SettingsCommand _settingsCommand;

    /// <summary>
    /// The /lobbyonly command (the Steam host's lobby-member check, 0.4.2).
    /// </summary>
    private readonly LobbyOnlyCommand _lobbyOnlyCommand = new();


    /// <summary>
    /// The NetServer instance to check whether the server is started.
    /// </summary>
    private readonly NetServer _netServer;

    /// <summary>
    /// When the host's game last saved, by the unscaled clock (any save: a bench too).
    /// </summary>
    private double _lastSave;

    /// <summary>
    /// When the autosave next looks whether it is due.
    /// </summary>
    private double _nextAutoSaveCheck;

    /// <summary>
    /// Whether a friend left since the host's game last saved (set on the network thread at a timeout).
    /// </summary>
    private volatile bool _friendLeft;

    /// <summary>(coop, 0.7.4) The mod save of the slot this game hosts, and the lock around its writes.</summary>
    private string _modSavePath = "";

    private readonly object _modSaveLock = new();

    public ModServerManager(
        NetServer netServer,
        PacketManager packetManager,
        ServerSettings serverSettings,
        UiManager uiManager,
        ModSettings modSettings
    ) : base(netServer, packetManager, serverSettings) {
        _netServer = netServer;
        _uiManager = uiManager;
        _modSettings = modSettings;
        _settingsCommand = new SettingsCommand(this, InternalServerSettings);
        SteelAlone.AuthKey = () => _modSettings.AuthKey;
    }

    /// <inheritdoc />
    protected override string? OwnGameVersion => GameVersion.Own();

    /// <inheritdoc />
    protected override bool NeedsCode(string uniqueIdentifier) =>
        !(ulong.TryParse(uniqueIdentifier, out var steamId) && SteamManager.IsFriend(steamId));

    /// <inheritdoc />
    public override void Initialize() {
        base.Initialize();

        // Start addon loading, since all addons that are also mods should be registered during the Awake phase of
        // their MonoBehaviour
        AddonManager.LoadAddons();

        // Register handlers for UI events
        _uiManager.RequestServerStartHostEvent += (_, port, _, transportType, inviteSecret) => {
            InviteSecret = inviteSecret;
            OnRequestServerStartHost(port, _modSettings.FullSynchronisation, transportType);
        };
        _uiManager.RequestServerStopHostEvent += OnStopHost;
        _uiManager.LeaveHostingEvent += OnLeaveHosting;

        // (coop, 0.7) On for as long as the game runs, not taken off at a server stop: only this puts it on, so a second
        // hosting in the same game wrote no friends' data with the host's saves. OnGameSave does nothing with no server.
        EventHooks.GameManagerSaveGame += OnGameSave;
        EventHooks.GameManagerStartNewGame += OnNewGame;
        SaveManager.LoadoutSettled += number => {
            lock (ServerSaveData) {
                ServerSaveData.Loadouts.Settle(number);
            }
        };
        MonoBehaviourUtil.Instance.OnUpdateEvent += AutoSaveIfDue;
        PlayerDisconnectEvent += player => {
            if (player.AuthKey != _modSettings.AuthKey) {
                _friendLeft = true;
            }
        };

        // Register application quit handler
        // ModHooks.ApplicationQuitHook += Stop;
    }

    /// <summary>
    /// Callback method for when the UI requests the server to be started as a host.
    /// </summary>
    /// <param name="port">The port to start the server on.</param>
    /// <param name="fullSynchronisation">Whether full synchronisation is enabled.</param>
    /// <param name="transportType">The type of transport to use.</param>
    private void OnRequestServerStartHost(int port, bool fullSynchronisation, TransportType transportType) {
        ItemSharingLocked = false;
        _lastSave = UnityEngine.Time.unscaledTimeAsDouble;
        _friendLeft = false;

        if (fullSynchronisation) {
            var profileId = global::GameManager.instance.profileID;
            var modSavePath = _modSavePath = Path.Combine(FileUtil.GetConfigPath(), $"user{profileId}.modsav");

            var modSaveFile = LoadModSave(modSavePath);

            // A mod save of an earlier game in this slot
            if (modSaveFile != null && OtherSaves(modSaveFile)) {
                MoveAside(modSavePath, "old");
                modSaveFile = null;
            }

            SlotDraws = modSaveFile?.Draws ?? SlotDraws;

            // The save keeps the item sharing value it was first hosted with; it must be known before the save data
            // is split into shared and per-player values
            if (modSaveFile?.ItemSharing is { } savedItemSharing) {
                InternalServerSettings.ItemSharing = savedItemSharing;
            }

            ItemSharingLocked = true;
            Logging.Logger.Info($"Item sharing is {(InternalServerSettings.ItemSharing ? "on" : "off")} for this save");

            // (coop, 0.3.22) deliveries with no carrier on record, or whose carrier was away at the last save, start
            // over, before the loaded save is shared
            lock (DeliveryResetLines) {
                DeliveryResetLines.Clear();
                try {
                    DeliveryResetLines.AddRange(DeliveryCarrier.ResetLoaded(
                        modSaveFile != null, modSaveFile?.Carriers == true, modSaveFile?.Uncarried ?? []
                    ));
                } catch (Exception e) {
                    Logging.Logger.Error($"Could not reset the deliveries left uncarried: {e}");
                }
            }

            // (0.7.4) before the host's crests and lockets are read: slots each player had opened alone are everyone's
            var serverSave = modSaveFile?.ToServerSaveData();
            if (InternalServerSettings.ItemSharing) {
                try {
                    OpenSlots.JoinOldSave(PlayerData.instance.unlockedBossScenes ??= [], serverSave?.PlayerLoadouts(_modSettings.AuthKey) ?? []);
                } catch (Exception e) {
                    Logging.Logger.Error($"Could not open the friends' crest slots for everyone:\n{e}");
                }
            }

            // Get the global save data from the save manager, which obtains the global save data from the loaded
            // save file that the user selected
            ServerSaveData.GlobalSaveData = SaveManager.GetCurrentSaveData(true, InternalServerSettings.ItemSharing);

            // Load remote players' player-specific data from disk for the current profile ID
            ServerSaveData.Dead = serverSave?.Dead ?? [];
            ServerSaveData.Names = serverSave?.Names ?? new Dictionary<string, string>();
            if (serverSave != null) {
                ServerSaveData.PlayerSaveData = serverSave.PlayerSaveData;
                ServerSaveData.GlobalSaveData = ModSaveLifecycle.MergeGlobalSaveData(
                    ServerSaveData.GlobalSaveData,
                    serverSave.GlobalSaveData,
                    index => SemiPersistence.AsAlone() &&
                             (SaveDataMapping.Instance.PersistentBoolIndices.ContainsSecond(index) ||
                              SaveDataMapping.Instance.PersistentIntIndices.ContainsSecond(index))
                );

                Logging.Logger.Info($"Loaded remote players' save data from: {modSavePath}");
            } else {
                ServerSaveData.PlayerSaveData = new Dictionary<string, Dictionary<ushort, byte[]>>();
                Logging.Logger.Info(
                    $"No remote player save file found at: {modSavePath}, initialized empty player save data."
                );
            }

            // (0.7.3) which story scenes each player has seen
            var pd = PlayerData.instance;
            ServerSaveData.FillOwnScenes(pd.unlockedBossScenes ??= [], _modSettings.AuthKey, pd.GetBool);

            // Lastly, we get the player save data from the save manager, which obtains the player save data from the
            // loaded save file that the user selected. We add this data to the server save as the local player
            ServerSaveData.PlayerSaveData[_modSettings.AuthKey!] =
                SaveManager.GetCurrentSaveData(false, InternalServerSettings.ItemSharing);
            ServerSaveData.HostAuthKey = _modSettings.AuthKey;
            ServerSaveData.Loadouts.Settle(int.MaxValue); // an earlier run's
            ServerSaveData.SeparateCarried(modSaveFile?.Uncarried);

            if (modSaveFile?.ItemSharing == null) {
                // Fix the item sharing value for this save right away
                try {
                    WriteModSave(profileId);
                } catch (Exception e) {
                    Logging.Logger.Error($"Could not write the mod save for slot {profileId}: {e}");
                }
            }
        }

        IEncryptedTransportServer transportServer = transportType switch {
            TransportType.Udp => new UdpEncryptedTransportServer(),
            TransportType.Steam => new SteamEncryptedTransportServer(),
            _ => throw new ArgumentOutOfRangeException(nameof(transportType), transportType, null)
        };

        Start(port, fullSynchronisation, transportServer);
    }

    /// <inheritdoc />
    protected override void RegisterCommands() {
        base.RegisterCommands();

        CommandManager.RegisterCommand(_settingsCommand);
        CommandManager.RegisterCommand(_lobbyOnlyCommand);
    }

    /// <inheritdoc />
    protected override void DeregisterCommands() {
        base.DeregisterCommands();

        CommandManager.DeregisterCommand(_settingsCommand);
        CommandManager.DeregisterCommand(_lobbyOnlyCommand);
    }

    /// <summary>
    /// (coop, 0.7) The host's Quit to Menu: UiManager.OnReturnToMainMenu, at the start of UIManager.ReturnToMainMenu,
    /// is the one raiser of RequestServerStopHostEvent. The stop comes before the game's quit save, and the save
    /// hook writes nothing with no server, so the friends' save data is written here first, in step with that save
    /// (NOTES 2720). Closing the window and a crash are not this path: the game saves nothing then.
    /// </summary>
    private void OnStopHost() {
        var pd = PlayerData.instance;
        if (pd != null && CoopAutoSave.WritesAtQuit(_netServer.IsStarted, FullSynchronisation, pd.disablePause,
                pd.disableSaveQuit) && WritesFriendsAtQuit()) {
            try {
                Logging.Logger.Info("The host quits to the menu: writing the friends' save data before the server stops");
                WriteModSave(global::GameManager.instance.profileID);
            } catch (Exception e) {
                Logging.Logger.Error($"Could not write the friends' save data at the host's quit: {e}");
            }
        }

        Stop();
    }

    /// <summary>
    /// (coop, 0.7.4) The host joins another game. Its save and the friends' data were just written together
    /// (OwnSave.Begin), and nothing is written here: the friends' data would then be newer than the host's save.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] // host_joins' twin skips it
    private void OnLeaveHosting() => Stop(Networking.Packet.Data.DisconnectReason.HostJoins);

    /// <summary>
    /// (coop, 0.7) host_quit_saves' twin switch: CoopQA skips it, and the quit writes nothing, as before.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool WritesFriendsAtQuit() => true;

    /// <summary>
    /// Intercepts native save events to serialize remote player-specific save data to disk.
    /// </summary>
    /// <param name="saveSlot">The save slot index.</param>
    private void OnGameSave(int saveSlot) {
        if (!_netServer.IsStarted || !FullSynchronisation) {
            return;
        }

        _lastSave = UnityEngine.Time.unscaledTimeAsDouble;
        _friendLeft = false;

        try {
            Logging.Logger.Info($"Intercepted native save for slot {saveSlot}. Saving remote players' save data...");

            WriteModSave(saveSlot);
        } catch (Exception e) {
            Logging.Logger.Error($"Could not save remote players' save data to disk: {e}");
            OwnSave.FriendsWritten = false;
        }
    }

    /// <summary>
    /// While friends are in, save the host's game every few minutes and when a friend leaves, with the game's own save
    /// (as quitting does): its save hook writes the friends' save data in the same moment, so after a crash the world
    /// and everyone's things come back in step (upstream review #5: friends' progress reached disk only at the host's
    /// bench). Only while the host's hero is in control (not dead, watching a fight, in a cutscene or between rooms)
    /// or (0.7.4) at rest, at a bench or in the pause menu; otherwise it waits. Looks once a second.
    /// </summary>
    private void AutoSaveIfDue() {
        var now = UnityEngine.Time.unscaledTimeAsDouble;
        if (now < _nextAutoSaveCheck || !_netServer.IsStarted || !FullSynchronisation) {
            return;
        }

        _nextAutoSaveCheck = now + 1;
        var gm = global::GameManager.instance;
        var hero = HeroController.SilentInstance;
        var pd = PlayerData.instance;
        var inControl = gm != null && !gm.IsInSceneTransition && hero != null && !hero.cState.dead &&
                        !hero.cState.transitioning && !hero.cState.hazardRespawning && pd.health > 0 &&
                        (gm.GameState == GlobalEnums.GameState.PLAYING && !gm.isPaused && hero.acceptingInput &&
                         !hero.controlReqlinquished ||
                         SavesAtRest() && CoopAutoSave.AtRest(OwnSave.Allowed(gm), pd.atBench, gm.isPaused,
                             hero.controlReqlinquished, pd.isInventoryOpen));
        var hostAuthKey = _modSettings.AuthKey;
        var friends = Players.Count(player => player.AuthKey != hostAuthKey);
        if (!CoopAutoSave.Due(now, _lastSave, friends, _friendLeft, inControl)) {
            return;
        }

        Logging.Logger.Info($"Saving the host's game with the friends' save data ({friends} in, a friend left: {_friendLeft})");
        _lastSave = now;
        _friendLeft = false;
        gm!.SaveGame(null);
    }

    /// <summary>(coop, 0.7.4) crash_save+rest's twin switch: off, no autosave at a bench or in the pause menu.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool SavesAtRest() => true;

    /// <summary>
    /// Write the remote players' save data and the save's item sharing value to the slot's mod save.
    /// </summary>
    /// <param name="saveSlot">The save slot index.</param>
    private void WriteModSave(int saveSlot) {
        // Create a copy of ServerSaveData for serialization; network updates write it on another thread
        ModSaveFile modSaveFile;
        // (0.7.4) what one dead for good carried is gone: their deliveries start over too
        var inGame = new HashSet<string>(Players.Where(player => !player.Dead).Select(player => player.AuthKey));
        lock (ServerSaveData) {
            modSaveFile = ModSaveFile.FromServerSaveData(ServerSaveData);
            // (coop, 0.3.22) carriers are kept; the items of players not in the game reset at the next start
            modSaveFile.Carriers = true;
            modSaveFile.Uncarried = ServerSaveData.Uncarried(inGame.Contains);
        }

        modSaveFile.ItemSharing = InternalServerSettings.ItemSharing;
        modSaveFile.HostPlayTime = PlayerData.instance.playTime;
        modSaveFile.Draws = ModSaveLifecycle.Recorded(OwnDraws(), SlotDraws, modSaveFile.Draws);

        // Filter out the host player's auth key to avoid duplicate/redundant data in the remote players' file
        var hostAuthKey = _modSettings.AuthKey;
        if (hostAuthKey != null) {
            modSaveFile.PlayerSaveData.Remove(hostAuthKey);
        }

        var configPath = FileUtil.GetConfigPath();
        if (!Directory.Exists(configPath)) {
            Directory.CreateDirectory(configPath);
        }

        var modSavePath = Path.Combine(configPath, $"user{saveSlot}.modsav");
        lock (_modSaveLock) {
            lock (ServerSaveData) modSaveFile.Dead = ServerSaveData.Dead.ToList();  // a death since the copy above
            Write(modSaveFile, modSavePath);
        }

        Logging.Logger.Info($"Remote players' save data successfully written to {modSavePath}");
    }

    /// <summary>Whether a mod save belongs to another save than the one loaded (<see cref="ModSaveLifecycle.Anothers"/>).</summary>
    internal static bool OtherSaves(ModSaveFile file) =>
        ModSaveLifecycle.Anothers(file.Draws, OwnDraws(), file.HostPlayTime, PlayerData.instance.playTime);

    /// <summary>
    /// The draws last known to be in the slot itself: of the save the game wrote last (<see cref="OwnSave.Register"/>), or of the
    /// mod save the hosting began with.
    /// </summary>
    internal static string? SlotDraws;

    /// <summary>The loaded save's draws; of the three rooms the names alone, as a find changes the rest.</summary>
    internal static string? OwnDraws() {
        var pd = PlayerData.instance;
        return ModSaveLifecycle.Draws(pd.mossBerryValueList, pd.GrubFarmerMimicValueList,
            pd.SteelQuestSpots?.Where(spot => spot != null).Select(spot => spot.SceneName));
    }

    /// <summary>
    /// (coop, 0.7.4) A new game in a slot: the mod save of the game before it goes aside at once, or a Steel Soul run that was
    /// over would end the new one too.
    /// </summary>
    private static void OnNewGame() {
        var slot = global::GameManager.instance.profileID;
        if (slot <= 0) return;  // a friend's game has no slot
        try {
            MoveAside(Path.Combine(FileUtil.GetConfigPath(), $"user{slot}.modsav"), "old");
        } catch (Exception e) {
            Logging.Logger.Error($"Could not move slot {slot}'s old mod save aside at a new game: {e}");
        }
    }

    internal static void Write(ModSaveFile modSaveFile, string modSavePath) {
        var tmpPath = modSavePath + ".tmp";
        File.WriteAllText(tmpPath, JsonConvert.SerializeObject(modSaveFile, Formatting.Indented));

        // Swap the new file in, so a crash while writing never leaves a half-written mod save behind
        if (File.Exists(modSavePath)) {
            File.Replace(tmpPath, modSavePath, null);
        } else {
            File.Move(tmpPath, modSavePath);
        }
    }

    /// <inheritdoc />
    public override bool SteelSoul =>
        FullSynchronisation && PlayerData.instance is { permadeathMode: not GlobalEnums.PermadeathModes.Off };

    /// <summary>
    /// (coop, 0.7.4) The death goes into the mod save as it lies on disk, nothing else in it changed: the friends' things
    /// there stay in step with the host's own save, which follows as soon as the host's hero is free.
    /// </summary>
    protected override void KeepDead() {
        try {
            lock (_modSaveLock) {
                if (LoadModSave(_modSavePath) is not { } modSaveFile) return;
                lock (ServerSaveData) {
                    modSaveFile.Dead = ServerSaveData.Dead.ToList();
                    modSaveFile.Names = new Dictionary<string, string>(ServerSaveData.Names);
                }

                Write(modSaveFile, _modSavePath);
            }
        } catch (Exception e) {
            Logging.Logger.Error($"Could not write the death to the mod save: {e}");
        }

        _friendLeft = true;
    }

    /// <summary>
    /// Read the slot's mod save. A file that cannot be read is moved aside, so writing a new one never destroys it.
    /// </summary>
    /// <param name="modSavePath">The path of the mod save.</param>
    /// <returns>The mod save, or null if there is none or it could not be read.</returns>
    internal static ModSaveFile? LoadModSave(string modSavePath) {
        if (!File.Exists(modSavePath)) {
            return null;
        }

        try {
            var modSaveFile = JsonConvert.DeserializeObject<ModSaveFile>(File.ReadAllText(modSavePath));
            if (modSaveFile != null) {
                return modSaveFile;
            }
        } catch (Exception e) {
            Logging.Logger.Error($"Could not load remote players' save data: {e}");
        }

        MoveAside(modSavePath, "unreadable");
        return null;
    }

    /// <summary>
    /// Rename a mod save to "[path].[reason]-[yyyyMMddHHmmss]", never over an earlier one.
    /// </summary>
    private static void MoveAside(string modSavePath, string reason) {
        if (ModSaveLifecycle.SetAside(modSavePath, reason, DateTime.Now) is { } newPath) {
            Logging.Logger.Info($"Moved mod save {modSavePath} to {newPath}");
        }
    }
}
