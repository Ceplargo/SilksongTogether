using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Api.Server;
using SSMP.Game.Client.Save;
using SSMP.Game.Server.Save;
using SSMP.Logging;
using SSMP.Networking.Packet.Data;
using SSMP.Util;

namespace SSMP.Game.Server;

/// <summary>
/// (coop, 0.7.4, Steel Soul with friends) The players dead for good: they stay connected and watch, but the living never
/// hear of them in a room, and they run none. The list is the save's own (<see cref="ServerSaveData.Dead"/>).
/// </summary>
internal abstract partial class ServerManager {
    /// <inheritdoc />
    public event Action? ServerStoppingEvent;

    /// <summary>Whether the save this server runs is a Steel Soul one.</summary>
    public virtual bool SteelSoul => false;

    /// <summary>Writes the list of the dead to disk at once.</summary>
    protected virtual void KeepDead() {
    }

    private List<string> Played => SteelRun.Played(ServerSaveData.PlayerSaveData.Keys, ServerSaveData.Names.Keys);

    /// <inheritdoc />
    public bool RunOver {
        get {
            lock (ServerSaveData) {
                return SteelRun.Over(SteelSoul, Played, ServerSaveData.Dead);
            }
        }
    }

    /// <inheritdoc />
    public bool PlayedAlone {
        get {
            lock (ServerSaveData) {
                return Played.Count <= 1;
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Living {
        get {
            lock (ServerSaveData) {
                return SteelRun.Living(Played, ServerSaveData.Dead, ServerSaveData.Names);
            }
        }
    }

    /// <inheritdoc />
    public IServerPlayer? Host => _playerData.Values.FirstOrDefault(player => player.AuthKey == ServerSaveData.HostAuthKey);

    /// <inheritdoc />
    public void LeftWhileDying(IServerPlayer player) {
        if (SteelRun.QuitKills(SteelSoul, true, player.SaidGoodbye, player.Dead)) DieForGood(player);
    }

    /// <inheritdoc />
    public void DieForGood(IServerPlayer dying) {
        if (!SteelSoul || dying is not ServerPlayerData player) return;

        lock (ServerSaveData) {
            if (!ServerSaveData.Dead.Add(player.AuthKey)) return;
        }

        var id = player.Id;
        Logger.Info($"Player {id} ({player.Username}) is dead for good");
        player.Dead = true;
        KeepDead();

        // gone for the living: out of their room and off their map
        var scene = player.CurrentScene;
        foreach (var other in _playerData.Values.Where(other => other.Id != id)) {
            var updates = _netServer.GetUpdateManagerForClient(other.Id);
            if (other.CurrentScene == scene) {
                updates?.EndMoveRepeats(id);
                updates?.AddPlayerLeaveSceneData(id, scene);
            }

            if (player.HasMapIcon) updates?.UpdatePlayerMapIcon(id, false);
        }

        player.HasMapIcon = false;
        if (FullSynchronisation && player.IsSceneHost) {
            var epoch = PassRoomOn(player, scene);
            _netServer.GetUpdateManagerForClient(id)?.SetSceneHostTransfer(scene, epoch, demote: true);
        }
    }

    /// <summary>
    /// The player who runs this room is out of it: the next living one there runs it. With none, nobody does and its
    /// enemies are forgotten, as in an empty room, whoever of the dead still looks at it.
    /// </summary>
    /// <returns>The room's new epoch.</returns>
    private uint PassRoomOn(ServerPlayerData from, string scene) {
        from.IsSceneHost = false;
        var there = _playerData.Values.Where(player => player.Id != from.Id && player.CurrentScene == scene).ToList();
        var epoch = GetNextSceneHostEpoch(scene);
        var next = RoomRunner.Next(there.Select(player => player.Dead).ToList());
        if (next < 0) {
            Logger.Info($"Player {from.Id} runs scene {scene} no longer: nobody living is there (epoch {epoch})");
            ForgetEntities(scene);
        } else {
            there[next].IsSceneHost = true;
            Logger.Info($"Player {from.Id} runs scene {scene} no longer: passed to {there[next].Id} (epoch {epoch})");
        }

        for (var i = 0; i < there.Count; i++) {
            _netServer.GetUpdateManagerForClient(there[i].Id)?.SetSceneHostTransfer(scene, epoch, demote: i != next);
        }

        return epoch;
    }

    /// <summary>
    /// The host's Steel Soul mode for a joining game, on or off: a friend in a Steel Soul host's save plays Steel Soul too,
    /// and one whose own last save was one doesn't bring it along. The one word of it: no game sends a change.
    /// </summary>
    private void AddMode(CurrentSave save) {
        if (SaveDataMapping.Instance.PlayerDataIndices.TryGetValue(ServerSaveData.SteelSoulVarName, out var index)) {
            save.SaveData[index] = EncodeUtil.EncodeSaveDataValue(SteelSoul ? 1 : 0, ServerSaveData.SteelSoulVarName);
        }
    }

    private void ForgetEntities(string scene) {
        foreach (var key in _entityData.Keys.Where(key => key.Scene == scene)) _entityData.TryRemove(key, out _);
    }
}
