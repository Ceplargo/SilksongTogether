using System.Collections.Generic;
using System.Linq;
using SSMP.Api.Server;
using SSMP.Api.Server.Networking;

namespace BossRule;

/// <summary>
/// BossRule's part in the host's server: passes a boss room's waiting line to everyone in that room, and keeps each
/// room's boss fight (who fights, who watches) so it survives a scene host change.
/// </summary>
internal class BossRuleServerAddon : ServerAddon {
    private readonly FightRooms _fights = new();
    private readonly DropTakes _drops = new();
    private readonly HeartGrants _grants = new();
    private readonly HeartsOn _hearts;
    private IServerApi? _api;
    private IServerAddonNetworkSender<BossPacketId>? _sender;

    public BossRuleServerAddon(IReadOnlyList<CutsceneEntry> cutscenes) => _hearts = new HeartsOn(cutscenes);

    protected override string Name => "BossRule";

    protected override string Version => BossRulePlugin.Version;

    public override bool NeedsNetwork => true;

    public override uint ApiVersion => 1;

    public override void Initialize(IServerApi serverApi) {
        _api = serverApi;
        _sender = serverApi.NetServer.GetNetworkSender<BossPacketId>(this);
        var receiver = serverApi.NetServer.GetNetworkReceiver<BossPacketId>(this, BossPacket.Create);
        receiver.RegisterPacketHandler<WaitStatus>(BossPacketId.WaitStatus, (_, packet) => {
            var inRoom = InRoom(packet.Scene);
            if (inRoom.Length > 0) _sender.SendSingleData(BossPacketId.WaitStatus, packet, inRoom);
        });
        receiver.RegisterPacketHandler<FightStarted>(BossPacketId.FightStarted, OnFightStarted);
        receiver.RegisterPacketHandler<BossReady>(BossPacketId.BossReady, (id, packet) => {
            var others = InRoom(packet.Scene).Where(p => p != id).ToArray();
            if (others.Length > 0) {
                _sender.SendSingleData(BossPacketId.BossReady, new BossReady { Scene = packet.Scene, Player = id }, others);
            }
        });
        receiver.RegisterPacketHandler<Downed>(BossPacketId.Downed, (id, packet) =>
            Tell(packet.Scene, _fights.Downed(packet.Scene, id, packet.Waits, Players(), packet.ForGood)));
        receiver.RegisterPacketHandler<Revive>(BossPacketId.Revive, (id, packet) =>
            Tell(packet.Scene, _fights.Revive(packet.Scene, packet.Player, id, Players())));
        receiver.RegisterPacketHandler<Revive>(BossPacketId.GaveUp, (id, packet) =>
            Tell(packet.Scene, _fights.GaveUp(id, Players())));
        receiver.RegisterPacketHandler<BossDefeated>(BossPacketId.BossDefeated,
            (_, packet) => Tell(packet.Scene, _fights.BossDefeated(packet.Scene)));
        receiver.RegisterPacketHandler<ArenaFollow>(BossPacketId.ArenaFollow, (id, packet) => {
            // (0.3.21) a static a set state keeps goes to every player: one who comes in later reads it
            // (0.7.4) and the number of a room a player just loaded: one who goes in later has it as theirs loads
            var to = LocalTraps.ToEveryone(packet.State) || DrawNumber.ToEveryone(packet.State)
                ? serverApi.ServerManager.Players.Select(p => p.Id)
                : InRoom(packet.Scene);
            var others = to.Where(p => p != id).ToArray();
            // (0.6 test PC) a fight's start that went in that game first names it: the scene host counts it a fighter
            packet.State = FollowedStart.Stamp(packet.State, id);
            if (others.Length > 0) _sender.SendCollectionData(BossPacketId.ArenaFollow, packet, others);
        });
        // SSMP hands a collection's items to the handler one by one
        receiver.RegisterPacketHandler<CutsceneState>(BossPacketId.CutsceneState, (id, state) => {
            // (0.5.1 world B) her ending's last state goes to every player: a game elsewhere plays the ending too
            var to = EndingRule.ToEveryone(state.Name, state.State) ? serverApi.ServerManager.Players.Select(p => p.Id) : InRoom(state.Scene);
            var others = to.Where(p => p != id).ToArray();
            state.From = id;  // (0.7 sounds B) a run's leader, the key of its heart's grant
            if (state.Seq == 1) {
                _grants.Opened(state.Name, id);
                TellHearts(_hearts.Started(id, state.Name));
            }
            if (others.Length > 0) _sender.SendCollectionData(BossPacketId.CutsceneState, state, others);
        });
        // (0.7 sounds B, NOTES 2154) a Silk Heart's +1: the run's first ask gives it, in the game whose return set the flag.
        // Limit, not fixed: the flag's update and the heart's reach the host one round trip apart, so a host save in that
        // gap followed by a crash before the next save leaves the flag alone on disk
        receiver.RegisterPacketHandler<RewardRun>(BossPacketId.RewardAsk, (id, ask) => {
            var granted = _grants.Ask(id, ask.Name, ask.Leader, OneGrant());
            Logger.Info($"BossRule: {ask.Name}'s reward asked by player {id}: {(granted ? "granted" : "refused")}");
            if (granted) Grant(id, ask.Name, ask.Leader);
        });
        receiver.RegisterPacketHandler<RewardRun>(BossPacketId.RewardGiven, (id, given) => _grants.Given(id, given.Name, given.Leader));
        // (0.7.4) Steel Soul with friends. First of all that hear a player leave: they forget who lay down
        serverApi.ServerManager.PlayerDisconnectEvent += player => {
            if (_fights.Dying(player.Id)) serverApi.ServerManager.LeftWhileDying(player);
            if (player.Dead) Buried(player);
            else TellGhosts();
        };
        serverApi.ServerManager.ServerStoppingEvent += () => {
            if (serverApi.ServerManager.Host is { } host && _fights.Dying(host.Id)) serverApi.ServerManager.LeftWhileDying(host);
        };
        serverApi.ServerManager.PlayerConnectEvent += player => TellGhosts(but: player.Id);  // that one asks
        receiver.RegisterPacketHandler<GhostWord>(BossPacketId.Ghosts, (_, _) => TellGhosts());
        receiver.RegisterPacketHandler<Revive>(BossPacketId.DeadForGood, (id, _) => {
            if (serverApi.ServerManager.GetPlayer(id) is not { } player) return;
            var known = player.Dead;
            serverApi.ServerManager.DieForGood(player);
            if (player.Dead && !known) Buried(player);
            else TellGhosts(only: id);  // the save is no Steel Soul one, or the game asks twice
        });
        // Two players' cues in one update: each goes out by itself, to the dead alone
        receiver.RegisterPacketHandler<MusicWord>(BossPacketId.Music, (id, word) => {
            word.Player = id;
            var dead = serverApi.ServerManager.Players.Where(p => p.Dead && p.Id != id).Select(p => p.Id).ToArray();
            if (dead.Length > 0) _sender.SendSingleData(BossPacketId.Music, word, dead);
        });
        // A mark goes to every other connected player, at most MarkBudget.Max of one player's a session
        var marks = new MarkBudget();
        receiver.RegisterPacketHandler<Mark>(BossPacketId.Mark, (id, packet) => {
            var others = serverApi.ServerManager.Players.Where(p => p.Id != id).Select(p => p.Id).ToArray();
            if (others.Length > 0 && marks.Take(id)) _sender.SendSingleData(BossPacketId.Mark, packet, others);
        });
        serverApi.ServerManager.PlayerDisconnectEvent += player => marks.Forget(player.Id);
        // (coop) A friend's talk and quests go to every other connected player, in any room: each game routes them itself
        receiver.RegisterPacketHandler<DialogueMessage>(BossPacketId.Dialogue, (id, message) => {
            var others = serverApi.ServerManager.Players.Where(p => p.Id != id).Select(p => p.Id).ToArray();
            if (others.Length > 0) _sender.SendCollectionData(BossPacketId.Dialogue, message, others);
        });
        // (0.3.21) An enemy drop's first take goes to every other player, whose games take their copies away; a later
        // take goes back to its taker, whose game gives the item back (one kill, one item)
        receiver.RegisterPacketHandler<DropTaken>(BossPacketId.DropTaken, (id, packet) => {
            if (_drops.Take(packet.Scene, packet.Id)) {
                var others = serverApi.ServerManager.Players.Where(p => p.Id != id).Select(p => p.Id).ToArray();
                if (others.Length > 0) _sender.SendCollectionData(BossPacketId.DropTaken, packet, others);
            } else {
                _sender.SendCollectionData(BossPacketId.DropTaken, new DropTaken { Scene = packet.Scene, Id = packet.Id, Lost = true }, id);
            }
        });

        // (0.3.21) A toll's payment sound goes to every other player: a game whose machine still waits plays it
        receiver.RegisterPacketHandler<TollCoins>(BossPacketId.TollCoins, (id, packet) => {
            var others = serverApi.ServerManager.Players.Where(p => p.Id != id).Select(p => p.Id).ToArray();
            if (others.Length > 0) _sender.SendSingleData(BossPacketId.TollCoins, packet, others);
        });

        // (0.3.22) Shakra's greeting goes to every other player: a game whose own greeting does not run plays it
        receiver.RegisterPacketHandler<GreetingState>(BossPacketId.Greeting, (id, packet) => {
            var others = serverApi.ServerManager.Players.Where(p => p.Id != id).Select(p => p.Id).ToArray();
            if (others.Length > 0) _sender.SendCollectionData(BossPacketId.Greeting, packet, others);
        });
        // (0.3.22) Shakra's fight in the scene host's game goes to every other player: a following game shows it
        receiver.RegisterPacketHandler<FightFrame>(BossPacketId.Fight, (id, packet) => {
            var others = serverApi.ServerManager.Players.Where(p => p.Id != id).Select(p => p.Id).ToArray();
            if (others.Length > 0) _sender.SendCollectionData(BossPacketId.Fight, packet, others);
        });
        // (0.7 sounds B) a room FSM's echoed state goes to every other player: a game whose FSM still waits plays it
        receiver.RegisterPacketHandler<EchoState>(BossPacketId.Echo, (id, packet) => {
            packet.Player = id;
            var others = serverApi.ServerManager.Players.Where(p => p.Id != id).Select(p => p.Id).ToArray();
            if (others.Length > 0) _sender.SendCollectionData(BossPacketId.Echo, packet, others);
        });

        // A player who leaves the room or the game stops fighting. SSMP does not report every room change as a leave,
        // so entering another room counts too
        serverApi.ServerManager.PlayerLeaveSceneEvent += player => Left(player.Id);
        serverApi.ServerManager.PlayerEnterSceneEvent += player => Left(player.Id, player.CurrentScene);
        serverApi.ServerManager.PlayerDisconnectEvent += player => {
            Left(player.Id);
            Tell("", _fights.Gone(player.Id, Players()));
        };
        // (0.7.2) one who comes in learns who lies there, and (0.7.3) whether a listed room's fight is on
        serverApi.ServerManager.PlayerEnterSceneEvent += player => {
            var down = _fights.DownIn(player.CurrentScene).Where(id => id != player.Id).ToArray();
            if (down.Length > 0) Send(player.CurrentScene, new FightOutcome(OutcomeKind.Down, down), player.Id);
            TellNews(player);
        };
        void TellNews(IServerPlayer player) {
            if (_fights.News(player.CurrentScene) is { } news) Send(player.CurrentScene, news, player.Id);
        }
        // (0.7 sounds B, NOTES 2154) the first game to join a server is the host's own, whose save it is: it gives back a
        // Silk Heart a 0.6 save lost (HeartRepair), once per server, through the normal save sync
        var repairSent = false;
        serverApi.ServerManager.PlayerConnectEvent += player => {
            if (repairSent) return;
            repairSent = true;
            _sender!.SendSingleData(BossPacketId.RepairHearts, new RewardRun { Name = "repair" }, player.Id);
        };
        // a stopped server raises no disconnect for its players: what it kept by player or by run goes here
        serverApi.ServerManager.ServerShutdownEvent += () => {
            repairSent = false;
            _hearts.Clear();
            _grants.Clear();
            _fights.Clear();
            _drops.Clear();
        };
        // (0.7.1 World, NOTES 2808) the rooms whose heart is being taken, to every game as they change and to one that
        // joins, which asks: told as it connects, its game has no addon ids yet and drops the word (p_ward_join)
        serverApi.ServerManager.PlayerEnterSceneEvent += player => {
            if (!player.Dead) TellHearts(_hearts.Entered(player.Id, player.CurrentScene));
        };
        serverApi.ServerManager.PlayerDisconnectEvent += player => TellHearts(_hearts.Gone(player.Id), player.Id);
        receiver.RegisterPacketHandler<RewardRun>(BossPacketId.HeartsOn, (id, _) =>
            _sender!.SendSingleData(BossPacketId.HeartsOn, new RewardRun { Name = _hearts.Word }, id));
        // (0.7.2) which room each player is in, for the marker toward a friend in another (FriendMarkers): to the others as
        // it changes, and all of them to one that joins, which asks
        serverApi.ServerManager.PlayerEnterSceneEvent += player => TellRoom(player, player.Dead ? [] :
            serverApi.ServerManager.Players.Where(p => p.Id != player.Id).Select(p => p.Id).ToArray());
        receiver.RegisterPacketHandler<Revive>(BossPacketId.Rooms, (id, _) => {
            foreach (var p in serverApi.ServerManager.Players) {
                if (p.Id != id && !p.Dead && p.CurrentScene.Length > 0) TellRoom(p, id);
                // (0.7.3) told as it connected, its game may have dropped the word
                if (p.Id == id) TellNews(p);
            }
        });
        void TellRoom(IServerPlayer player, params ushort[] to) {
            if (to.Length > 0) {
                _sender!.SendCollectionData(BossPacketId.Rooms, new Revive { Player = player.Id, Scene = player.CurrentScene }, to);
            }
        }
        // (0.7 sounds B, NOTES 2154) a grantee gone before it gave: the grant to the next that asked in its run
        serverApi.ServerManager.PlayerDisconnectEvent += player => {
            foreach (var (to, name) in _grants.Gone(player.Id)) {
                Logger.Info($"BossRule: {name}'s grant passes from player {player.Id}, gone, to player {to}");
                Grant(to, name, HeartGrants.Me);
            }
        };

        Logger.Info("BossRule server add-on registered");
    }

    /// <summary>
    /// (0.7.4) A player is dead for good: their fights go on without them, whoever waited down with nobody left standing
    /// dies too, and everyone is told.
    /// </summary>
    private void Buried(IServerPlayer player) {
        Left(player.Id);
        Tell("", _fights.Gone(player.Id, Players()));
        _api!.ServerManager.BroadcastMessage($"{player.Username} is dead for good.");
        TellGhosts();
    }

    private void TellGhosts(ushort? only = null, ushort? but = null) {
        var server = _api!.ServerManager;
        var players = server.Players.ToArray();
        var (steel, over, living) = (server.SteelSoul, server.RunOver, server.Living.ToArray());
        foreach (var to in players.Where(p => (only == null || p.Id == only) && p.Id != but)) {
            _sender!.SendSingleData(BossPacketId.Ghosts, new GhostWord {
                Steel = steel, Here = to.Dead, Over = over, Living = living, PlayedAlone = server.PlayedAlone,
                Others = players.Where(p => p.Dead && p.Id != to.Id).Select(p => p.Id).ToArray()
            }, to.Id);
        }
    }

    private void OnFightStarted(ushort id, FightStarted packet) {
        var fighters = packet.Fighters.ToList();
        if (packet.SenderFights) fighters.Add(id);
        // A fight already on in that room stays as it is (a new scene host's game may report its start again)
        if (!_fights.Start(packet.Scene, packet.Flag, fighters, out var word)) {
            Logger.Info($"A start in {packet.Scene} came while its fight was on; the fight stays as it is");
            return;
        }

        // Each player in the room learns the fighters and their own id
        foreach (var player in InRoom(packet.Scene)) {
            _sender!.SendSingleData(BossPacketId.FightStarted, new FightStarted {
                Scene = packet.Scene, Flag = packet.Flag, Fighters = fighters.ToArray(), Self = player, Word = word
            }, player);
        }
    }

    /// <summary>
    /// A player left the fights in every room but <paramref name="stillIn"/>.
    /// </summary>
    private void Left(ushort id, string? stillIn = null) {
        foreach (var (scene, outcome) in _fights.Left(id, stillIn)) Tell(scene, outcome);
    }

    /// <summary>
    /// Send an outcome to the players it names and to everyone in its room (they know who lies there).
    /// </summary>
    private void Tell(string scene, FightOutcome? outcome) {
        if (outcome == null) return;

        var connected = _api!.ServerManager.Players.Select(p => p.Id).ToHashSet();
        foreach (var id in InRoom(scene).Union(outcome.Players).Where(connected.Contains).ToArray()) Send(scene, outcome, id);
    }

    private void Send(string scene, FightOutcome outcome, ushort to) =>
        _sender!.SendCollectionData(BossPacketId.Outcome, new Outcome {
            Scene = scene, Kind = (byte) outcome.Kind, Players = outcome.Players.ToArray(), Self = to, Word = outcome.Word
        }, to);

    /// <summary>The living players (0.7.4: one dead for good neither stands nor lies).</summary>
    private PlayerAt[] Players() =>
        _api!.ServerManager.Players.Where(p => !p.Dead).Select(p => new PlayerAt(p.Id, p.CurrentScene)).ToArray();

    private void TellHearts(bool changed, ushort? gone = null) {
        if (!changed) return;
        var to = _api!.ServerManager.Players.Select(p => p.Id).Where(p => p != gone).ToArray();
        if (to.Length > 0) _sender!.SendSingleData(BossPacketId.HeartsOn, new RewardRun { Name = _hearts.Word }, to);
    }

    private void Grant(ushort to, string name, ushort leader) =>
        _sender!.SendSingleData(BossPacketId.RewardGrant, new RewardRun { Name = name, Leader = leader }, to);

    /// <summary>(0.7 sounds B, NOTES 2154) Whether a heart run's reward is granted once (off: every ask, two adds).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool OneGrant() => true;

    private ushort[] InRoom(string scene) =>
        _api!.ServerManager.Players.Where(p => p.CurrentScene == scene).Select(p => p.Id).ToArray();
}
