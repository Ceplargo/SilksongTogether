using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SSMP.Api.Client;
using SSMP.Api.Client.Networking;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// BossRule's part in each player's game: holds a boss fight's start until everyone is in the arena (every game runs
/// its own arena, so every game holds), lets a player who goes down in the fight watch, and keeps the room's cutscenes
/// in step (CutsceneFollower).
/// </summary>
internal class BossRuleClientAddon : ClientAddon {
    private readonly IReadOnlyList<BossEntry> _bosses;
    private StartGate? _gate;
    private Spectate? _spectate;
    private ArenaFollower? _follower;
    private CutsceneFollower? _cutscenes;
    private readonly IReadOnlyList<CutsceneEntry> _cutsceneCatalog;
    private RoomEnd? _roomEnd;
    private bool _wantArm;
    private bool _connected;
    private INetClient? _net;
    private float _nextArmTry;
    private float _nextReadyLook;
    private string? _readySent;
    private System.Action<string>? _sendReady;

    public BossRuleClientAddon(IReadOnlyList<BossEntry> bosses, IReadOnlyList<CutsceneEntry> cutscenes) {
        _bosses = bosses;
        _cutsceneCatalog = cutscenes;
    }

    protected override string Name => "BossRule";

    protected override string Version => BossRulePlugin.Version;

    public override bool NeedsNetwork => true;

    public override uint ApiVersion => 1;

    public override void Initialize(IClientApi clientApi) {
        _net = clientApi.NetClient;
        // (0.7.4) a ghost only watches: nothing its game does on its own reaches the others
        var sender = new SessionSender(_net.GetNetworkSender<BossPacketId>(this), id => Offline() || Ghosts.Here &&
            id is not (BossPacketId.Ghosts or BossPacketId.DeadForGood or BossPacketId.Rooms or BossPacketId.HeartsOn));
        var receiver = clientApi.NetClient.GetNetworkReceiver<BossPacketId>(this, BossPacket.Create);
        receiver.RegisterPacketHandler<WaitStatus>(BossPacketId.WaitStatus, packet => {
            if (packet.Message != "") clientApi.UiManager.ChatBox.AddMessage(packet.Message);
        });

        GhostHero.Make(clientApi.ClientManager, () => _connected,  // (0.7.4)
            () => sender.SendSingleData(BossPacketId.DeadForGood, new Revive()));
        receiver.RegisterPacketHandler<GhostWord>(BossPacketId.Ghosts, Ghosts.Word);
        receiver.RegisterPacketHandler<MusicWord>(BossPacketId.Music, GhostMusic.Told);
        GhostMusic.Send = word => sender.SendSingleData(BossPacketId.Music, word);
        _spectate = new Spectate(clientApi.ClientManager, _bosses,
            (scene, waits, forGood) => sender.SendSingleData(BossPacketId.Downed, new Downed { Scene = scene, Waits = waits, ForGood = forGood }),
            scene => sender.SendSingleData(BossPacketId.BossDefeated, new BossDefeated { Scene = scene }),
            scene => sender.SendSingleData(BossPacketId.GaveUp, new Revive { Scene = scene }),
            (scene, player) => sender.SendSingleData(BossPacketId.Revive, new Revive { Scene = scene, Player = player }));
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => _spectate.OnLeft(player.Id);  // (0.7.2)
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => _spectate.OnLeft(player.Id));
        receiver.RegisterPacketHandler<FightStarted>(BossPacketId.FightStarted, packet => {
            _spectate.OnFightStarted(packet);
            _gate?.FollowStart(packet.Scene, packet.Flag);
        });
        receiver.RegisterPacketHandler<BossReady>(BossPacketId.BossReady, packet => {
            StartGate.Loaded.Ready(packet.Player, packet.Scene);
            Debug.Log($"[BossRule] Player {packet.Player}'s game has the boss of {packet.Scene}");
        });
        // A player who comes into this room learns that this game has its boss (they missed the first word); one who
        // leaves it, or the game, has to say so again
        clientApi.ClientManager.PlayerEnterSceneEvent += _ => _readySent = null;
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => StartGate.Loaded.Forget(player.Id);
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => StartGate.Loaded.Forget(player.Id));
        _sendReady = scene => sender.SendSingleData(BossPacketId.BossReady, new BossReady { Scene = scene });
        receiver.RegisterPacketHandler<Outcome>(BossPacketId.Outcome, packet => {
            _spectate.OnOutcome(packet);
            if ((OutcomeKind) packet.Kind == OutcomeKind.Won) _gate?.EndFollowed(packet.Scene, BossCatalog.EndsWhenSaved(_bosses, packet.Scene));
        });

        // print only (a gate's friend's ground bell up 0.69 s after the host's): each arena follow message with its
        // time in both games, so a late one, or one a second in the same send replaced (single data), shows
        void SendFollow(string scene, string flag, string state) {
            if (Offline()) return;
            Debug.Log($"[BossRule] ArenaFollow sent: {state} ({scene})");
            var follow = new ArenaFollow { Scene = scene, Flag = flag, State = state };
            sender.SendCollectionData(BossPacketId.ArenaFollow, follow);
        }

        _follower = new ArenaFollower(SendFollow);
        StartGate.TellSceneHost = (scene, flag) => SendFollow(scene, flag, StartGate.StartedPrefix);
        _roomEnd = new RoomEnd(SendFollow);
        DoorBells.Send = state => {
            var scene = GameManager.SilentInstance?.sceneName;
            if (_connected && _bosses.FirstOrDefault(e => e.Scene == scene) is { } room) {
                SendFollow(room.Scene, room.Flag, state);
            }
        };
        // A cutscene's states go as collection data, each one numbered: as single data a second state in one send
        // overwrote the first. The server sends them to the room's other players only
        _cutscenes = new CutsceneFollower(_cutsceneCatalog, (scene, name, state, seq, to) => {
            if (_connected) {
                sender.SendCollectionData(BossPacketId.CutsceneState,
                    new CutsceneState { Scene = scene, Name = name, State = state, Seq = seq, To = to });
            }
        }, () => clientApi.ClientManager.IsSceneHost);
        // SSMP hands a collection's items to the handler one by one, in their order
        receiver.RegisterPacketHandler<CutsceneState>(BossPacketId.CutsceneState,
            s => _cutscenes?.Received(s.Scene, s.Name, s.State, s.Seq, s.From, s.To));
        // (0.7 sounds B, NOTES 2154) a Silk Heart's +1 asked of the server at this game's own add, given on its grant
        CutsceneFollower.SendReward = (id, run) => {
            if (!_connected) return false;
            sender.SendSingleData(id, run);
            return true;
        };
        receiver.RegisterPacketHandler<RewardRun>(BossPacketId.RewardGrant, grant => CutsceneFollower.Granted(grant.Name));
        receiver.RegisterPacketHandler<RewardRun>(BossPacketId.RepairHearts, _ => CutsceneFollower.RepairDue = true);
        FriendMarkers.Make(clientApi, () => _connected);  // (0.7.2)
        receiver.RegisterPacketHandler<Revive>(BossPacketId.Rooms, room => {
            FriendMarkers.Told(room.Player, room.Scene);
            Ghosts.InRoom(room.Player, room.Scene);
        });
        receiver.RegisterPacketHandler<RewardRun>(BossPacketId.HeartsOn, on => HeartRooms.Told(on.Name));  // (0.7.1)
        GroundBells.Send = DoorBells.Send;
        GroundBells.NotSceneHost = () => _connected && !clientApi.ClientManager.IsSceneHost;
        GroundPins.Send = DoorBells.Send;  // (0.7 hits) the scene host's Ground Pin breaks, to the room's other players
        GroundPins.NotSceneHost = GroundBells.NotSceneHost;
        // (coop, 0.3.23) stamped as it goes: how long this game was frozen just before (FrameGaps)
        MultiHits.Send = message => DoorBells.Send(MultiHitPath.Stamp(message, MultiHits.Frozen()));
        MultiHits.NotSceneHost = GroundBells.NotSceneHost;
        MultiHits.SceneHost = () => _connected && clientApi.ClientManager.IsSceneHost;
        AngelGrabEnd.SceneHost = () => clientApi.ClientManager.IsSceneHost;
        MultiHits.Username = () => clientApi.ClientManager.Username;
        MultiHits.PlayerObject = name => clientApi.ClientManager.Players
            .FirstOrDefault(p => p.Username == name && p.IsInLocalScene)?.PlayerObject;
        ArenaWins.Send = (scene, state) => SendFollow(scene, "", state);
        FreeStarts.Send = DoorBells.Send;  // to the room's other players, as the door bells go
        TrapFollow.Send = (scene, state) => SendFollow(scene, "", state);  // any room, as arena wins go
        BenchBells.Send = TrapFollow.Send;  // (0.3.21) a struck bench bell, to the room's other players
        ContactFollow.Send = TrapFollow.Send;  // (0.3.21) a box that brings things out, to the room's other players
        LavaPlatform.Send = TrapFollow.Send;  // (0.7.1 looks) the Lava Challenge's respawn platform, to the room's other players
        // (0.7.1 looks, S44) a ridden lift, to the room's other players; several words a second, so none is logged
        LiftPictures.Send = (scene, state) => {
            if (_connected) sender.SendCollectionData(BossPacketId.ArenaFollow, new ArenaFollow { Scene = scene, Flag = "", State = state });
        };
        FleaPictures.Send = LiftPictures.Send;  // (0.7.2) a Flea Festival game's sprites, to the room's other players
        NpcPlaces.Send = LiftPictures.Send;  // (0.7.3) where the bay's bartender and attendant are, to the room's other players
        NpcPlaces.SceneHost = () => clientApi.ClientManager.IsSceneHost;
        NpcPlaces.Username = () => clientApi.ClientManager.Username;
        NpcPlaces.Friends = into => HiddenAreas.Friends?.Invoke(into);
        clientApi.ClientManager.PlayerEnterSceneEvent += _ => NpcPlaces.Came();
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => NpcPlaces.Left(player.Username);
        LampFollow.Send = TrapFollow.Send;  // (0.7 looks) a hero in or out of a weaver heat lamp, to the room's other players
        RumbleFollow.Send = TrapFollow.Send;  // (0.7.2) a world rumble or dust storm this game drew, to the room's other players
        RumbleFollow.NotSceneHost = GroundBells.NotSceneHost;
        StartleFollow.Send = TrapFollow.Send;  // (0.7.2) a noise that startled Garmond, to the room's other players
        LaceHeart.Send = TrapFollow.Send;  // (0.7.1) Lace's Silk Heart out, to the room's other players
        SmashFollow.Send = TrapFollow.Send;  // (0.7 looks) the scene host's breaks of a breakable tile
        SmashFollow.NotSceneHost = GroundBells.NotSceneHost;
        BrokenProps.Send = TrapFollow.Send;  // (0.7.1 world) the props broken before a player came in
        BreakDraws.Send = TrapFollow.Send;  // (0.7.2) the number a barrel's lava rock draws by on this visit
        RockBreaks.Send = TrapFollow.Send;  // (0.7.1 world) the props the scene host's flung rock broke
        RockBreaks.SceneHost = () => _connected && clientApi.ClientManager.IsSceneHost;
        RockBreaks.NotSceneHost = GroundBells.NotSceneHost;
        BrokenProps.Username = () => clientApi.ClientManager.Username;
        ShipsBack.Send = TrapFollow.Send;  // (0.7.3) an airship made anew by a fall
        ShipsBack.Company = () => BrokenProps.Company!();
        BenchRests.Send = TrapFollow.Send;  // (0.7.3) this player's rest at a bench
        BenchRests.Company = () => _connected && BrokenProps.Company!();
        BenchRests.SceneHost = () => clientApi.ClientManager.IsSceneHost;
        QuietClean.Connected = () => _connected;  // (0.7.4)
        QuietClean.SceneHost = BenchRests.SceneHost;
        SubsRise.Send = TrapFollow.Send;  // (0.7.3) a submarine that rose for one player
        SubsRise.Company = () => BrokenProps.Company!();
        EggBreaks.Send = TrapFollow.Send;  // (0.7.3) a jelly egg that broke in this game
        EggBreaks.Company = () => _connected && BrokenProps.Company!();
        BrokenProps.Company = () => clientApi.ClientManager.Players.Any(p => p.IsInLocalScene);
        BreakDraws.Company = () => _connected && BrokenProps.Company();
        SharedPicks.Send = LiftPictures.Send;  // (0.7.4) how often each of the room's scripts picked, to the room's other players
        SharedPicks.Company = BreakDraws.Company;
        SharedPicks.SceneHost = () => clientApi.ClientManager.IsSceneHost;
        SharedPicks.Username = () => clientApi.ClientManager.Username;
        TrapdoorFollow.Send = TrapFollow.Send;  // (0.7 sounds A) a dock pipe trapdoor opened, to the room's other players
        PlateFollow.Send = TrapFollow.Send;  // (0.4) a pressure plate pressed (Dock_15's steam door), to the room's other players
        CocoonFollow.Send = LiftPictures.Send;  // (0.7.3) the scene host's Health Cocoon stirs, to the room's other players
        CocoonFollow.NotSceneHost = GroundBells.NotSceneHost;
        SporeFollow.Send = LiftPictures.Send;  // (0.7.3) a saltspore set off, to the room's other players; not logged
        MiteTrapFollow.Send = TrapFollow.Send;  // (0.7 hits) this game's hero in a waiting Mite Trap, to the room's other players
        JailerCatches.Send = TrapFollow.Send;  // (0.7.1 hits) this game's hero caught by a Slab Jailer, to the room's other players
        JailerCatches.SceneHost = MultiHits.SceneHost;
        ClamGrabs.Send = TrapFollow.Send;  // (0.7.3) this game's hero in a Clam Goomba's mouth, to the room's other players
        ClamGrabs.SceneHost = MultiHits.SceneHost;
        FlyGrabs.Send = TrapFollow.Send;  // (0.7.4) this game's hero held by a Gloomfly, to the room's other players
        FlyGrabs.SceneHost = MultiHits.SceneHost;
        MiteTrapHold.Send = TrapFollow.Send;  // (0.7.1 looks, S20) that hero held in it and let go, to the room's other players
        ClockFollow.Send = TrapFollow.Send;  // (0.4 world Task 16) own-clock hazards' phases, to the room's other players
        ClockFollow.SceneHost = () => _connected && clientApi.ClientManager.IsSceneHost; ClockFollow.Connected = () => _connected;
        clientApi.ClientManager.SceneHostChangedEvent += _ => ClockFollow.HostChanged();  // (0.7 looks) another sender's clock
        StepFollow.Send = TrapFollow.Send;  // (0.5 World B) the grind platforms' and junk chutes' steps, to the room
        // (0.7.3) the storm island's rising sea, one for the room; several words a second, so none is logged
        SeaFollow.Send = LiftPictures.Send; SeaFollow.Client = clientApi.ClientManager;
        clientApi.ClientManager.SceneHostChangedEvent += _ => SeaFollow.HostChanged();
        // (0.7.3) the bay's lightning and passing islands, a few words a second: not logged either
        SkyFollow.Send = LiftPictures.Send; SkyFollow.SceneHost = ClockFollow.SceneHost;
        PodFollow.Send = LiftPictures.Send; PodFollow.SceneHost = ClockFollow.SceneHost;  // (0.7.4) the Blue Whale's pods
        StepFollow.SceneHost = ClockFollow.SceneHost; StepFollow.Connected = ClockFollow.Connected;
        MazeFollow.Send = TrapFollow.Send; MazeFollow.SceneHost = ClockFollow.SceneHost;  // (0.5 World B) the Dust Maze's trap layout
        LilyTrapFollow.Send = TrapFollow.Send; LilyTrapFollow.SceneHost = ClockFollow.SceneHost;  // (0.7.1) the lily pads that bite
        HeartRooms.SceneHost = ClockFollow.SceneHost;
        CopyTalk.Send = TrapFollow.Send; CopyTalk.SceneHost = ClockFollow.SceneHost;  // (0.7.1) talks with a copy
        CopyTalk.Username = () => clientApi.ClientManager.Username;
        PinstressTalk.Send = TrapFollow.Send;  // (0.7.4) the Pinstress in the snow: one sleep and one talk for the room
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => CopyTalk.Left(player.Username);
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => CopyTalk.Left(player.Username));
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => PinstressTalk.Left(player.Username);
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => PinstressTalk.Left(player.Username));
        // the players, copied when their count changes and once a second (optimization, fix C: a foreach over the
        // interface allocated each frame, test PC job 32b)
        var players = new List<IClientPlayer>();
        var nextCopy = 0f;
        HiddenAreas.Friends = into => {
            var all = clientApi.ClientManager.Players;
            if (all.Count != players.Count || Time.unscaledTime >= nextCopy) {
                players.Clear();
                players.AddRange(all);
                nextCopy = Time.unscaledTime + 1f;
            }
            foreach (var p in players) {
                if (p.IsInLocalScene && p.PlayerObject != null) into.Add(p.PlayerObject);
            }
        };
        PerformWake.Send = (scene, state) => SendFollow(scene, "", state);
        NeedolinHeard.Send = (scene, state) => SendFollow(scene, "", state);  // (0.7 sounds A) this game's Needolin, to the room
        // (0.7.1 hits) this game's taunt, to the room; the scene host's Cogworkers in range hear it
        TauntHeard.Send = (scene, state) => { if (_connected) SendFollow(scene, "", state); };
        TauntHeard.SceneHost = () => _connected && clientApi.ClientManager.IsSceneHost;
        HeroHides.Send = (scene, state) => SendFollow(scene, "", state);  // (0.4) this game's hero hidden or shown, to the room
        HeroHides.Username = () => Offline() ? null : clientApi.ClientManager.Username;
        HeroHides.PlayerObject = MultiHits.PlayerObject;
        clientApi.ClientManager.PlayerEnterSceneEvent += player => {
            HeroHides.Entered(player.Username);  // (0.5.1) its copy comes in drawn
            HeroHides.Joined();
            LampFollow.Joined();  // (0.7 looks) the lamps this game's hero is in, to the player who came
            LaceHeart.Joined();  // (0.7.1) Lace's Silk Heart out here, to the player who came
            GroundPins.Joined();  // (0.7 hits) the Ground Pins broken here, to the player who came
            StateEcho.Joined();  // (0.7.1) the Flower Queen's opening, to the player who came
        };
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => HeroHides.Left(player.Username);
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => HeroHides.Left(player.Username));
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => JailerCatches.Left(player.Username);  // (0.7.1 hits)
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => JailerCatches.Left(player.Username));
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => FlyGrabs.Left(player.Username);  // (0.7.4)
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => FlyGrabs.Left(player.Username));
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => LavaPlatform.Left(player.Username);  // (0.7.1 looks)
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => LavaPlatform.Left(player.Username));
        // a melody a player set off ends here when they leave the room or the game
        clientApi.ClientManager.PlayerLeaveSceneEvent += player => StateEcho.Left(player.Id);
        clientApi.ClientManager.PlayerDisconnectEvent += KnownPlayer.Only<IClientPlayer>(player => StateEcho.Left(player.Id));
        ArenaWins.SceneHost = MultiHits.SceneHost;
        ArenaWins.NotSceneHost = GroundBells.NotSceneHost;
        ArenaWins.CatalogRoom = scene => BossCatalog.ArenaRoom(_bosses, scene, ArenaWins.OrdinaryCatalogArenas());
        ArenaWaves.InFight = battle => _gate?.InFight(battle) == true;
        ArenaHold.Client = clientApi.ClientManager;
        ArenaHold.SendStatus = (scene, message) =>
            sender.SendSingleData(BossPacketId.WaitStatus, new WaitStatus { Scene = scene, Message = message });
        LavaHold.Client = clientApi.ClientManager;
        LavaHold.SendStatus = ArenaHold.SendStatus;
        LaceLift.Client = clientApi.ClientManager;  // (0.7.2) the lift to Lace's tower waits for everyone
        LaceLift.SendStatus = ArenaHold.SendStatus;
        LaceLift.Send = TrapFollow.Send;
        receiver.RegisterPacketHandler<ArenaFollow>(BossPacketId.ArenaFollow, packet => {
            // (0.7.1 looks, S44) another player rides a lift there: a picture of it here; not logged, as it is sent
            if (packet.State.StartsWith(LiftPictures.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) LiftPictures.Echo(packet.State.Substring(LiftPictures.Prefix.Length));
                return;
            }

            // (0.7.2) another player plays a Flea Festival game there; not logged, as it is sent
            if (packet.State.StartsWith(FleaPictures.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) FleaPictures.Echo(packet.State.Substring(FleaPictures.Prefix.Length));
                return;
            }

            // (0.7.3) where the bay's bartender and attendant are in the leading game, told every 2 s: not logged
            if (packet.State.StartsWith(NpcPlaces.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) NpcPlaces.Echo(packet.State.Substring(NpcPlaces.Prefix.Length));
                return;
            }

            // (0.7.3) the rising sea: another player's start or catch, or the scene host's height
            if (packet.State.StartsWith(RisingSea.Prefix)) {
                SeaFollow.Echo(packet.State.Substring(RisingSea.Prefix.Length));
                return;
            }

            // (0.7.3) the bay's sky: the scene host's draw, or an ask for it
            if (packet.State.StartsWith(SkyPicks.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) SkyFollow.Echo(packet.State.Substring(SkyPicks.Prefix.Length));
                return;
            }

            // (0.7.4) a pod on the Blue Whale's vines starts to sizzle in the scene host's game
            if (packet.State.StartsWith(VinePods.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) PodFollow.Echo(packet.State.Substring(VinePods.Prefix.Length));
                return;
            }

            // (0.5 world B Task 6) the scene host tells its wins again every second: only the first is logged
            if ((!packet.State.StartsWith(ArenaWins.Prefix) ||
                 !ArenaWins.Told(packet.Scene, packet.State.Substring(ArenaWins.Prefix.Length))) &&
                !SlabFights.Told(packet.Scene, packet.State))  // (0.5.1 world A) the Slab's fight, told every second
                Debug.Log($"[BossRule] ArenaFollow received: {packet.State} ({packet.Scene})");
            // (0.3.21) another player's set state that keeps a game static (the Lech's wound): this game keeps it
            // too, in any room, so it reads it on its next entry; the word goes on to the room's echo below
            if (packet.State.StartsWith(TrapFollow.Prefix)) TrapFollow.KeepStatic(packet.State.Substring(TrapFollow.Prefix.Length));
            BreakDraws.KeepTold(packet.Scene, packet.State);  // (0.7.4) the number of a room this player may go into later
            if (GameManager.SilentInstance?.sceneName != packet.Scene) return;
            // another player's hero was caught by a boss's multi-hitter there: the scene host's game sends its connect
            if (packet.State.StartsWith(MultiHits.Prefix)) {
                MultiHits.Received(packet.State.Substring(MultiHits.Prefix.Length));
                return;
            }

            // the scene host's ground bell holder rose: this game's rises too, if it follows the scene host
            if (packet.State.StartsWith(GroundBells.Prefix)) {
                GroundBells.Echo(packet.State.Substring(GroundBells.Prefix.Length));
                return;
            }

            // (0.7 hits) the scene host's Ground Pin broke: this game's breaks too, if it follows the scene host
            if (packet.State.StartsWith(GroundPins.Prefix)) {
                GroundPins.Echo(packet.State.Substring(GroundPins.Prefix.Length));
                return;
            }

            // the scene host's game won an ordinary arena: this game's ends too
            if (packet.State.StartsWith(ArenaWins.Prefix)) {
                ArenaWins.Received(packet.Scene, packet.State.Substring(ArenaWins.Prefix.Length));
                return;
            }

            // (0.5.1 world A) the scene host's fight in Slab_16: this game takes it (SlabFights)
            if (packet.State.StartsWith(SlabFights.Prefix)) {
                SlabFights.Received(packet.Scene, packet.State.Substring(SlabFights.Prefix.Length));
                return;
            }

            // another game in the room started an ordinary arena by its own act: this game's starts too (2026-11-20)
            if (packet.State.StartsWith(ArenaStart.Prefix)) {
                ArenaStarts.Received(packet.Scene, packet.State.Substring(ArenaStart.Prefix.Length));
                return;
            }

            // the scene host's game started an ordinary arena or one of its waves: this game's follows
            if (packet.State.StartsWith(ArenaWaves.Prefix)) {
                ArenaWaves.Received(packet.Scene, packet.State.Substring(ArenaWaves.Prefix.Length));
                return;
            }

            // (0.7.1) a piece of the arena an enemy broke there, for a game that came in after
            if (packet.State.StartsWith(ArenaPiecesRule.Prefix)) {
                ArenaWaves.ReceivedPiece(packet.Scene, packet.State.Substring(ArenaPiecesRule.Prefix.Length));
                return;
            }

            // (0.7) the children that left its waves unfought there, for this game's takeover
            if (packet.State.StartsWith(ArenaLeft.Prefix)) {
                ArenaWaves.ReceivedLeft(packet.Scene, packet.State.Substring(ArenaLeft.Prefix.Length));
                return;
            }

            // (0.3.23) another game's fight in this room is on: a game that came in after its start starts its own
            if (packet.State.StartsWith(FreeStarts.RunningPrefix)) {
                FreeStarts.Late(packet.State.Substring(FreeStarts.RunningPrefix.Length));
                return;
            }

            // (0.3.23) another game's fight in this room is on: a game that came in after its start starts its own
            if (packet.State.StartsWith(FreeStarts.RunningPrefix)) {
                FreeStarts.Late(packet.State.Substring(FreeStarts.RunningPrefix.Length));
                return;
            }

            // another player freed the room's boss from its trap: this game's frees too, the scene host's as well
            if (packet.State.StartsWith(FreeStarts.Prefix)) {
                FreeStarts.Echo(packet.State.Substring(FreeStarts.Prefix.Length));
                return;
            }

            // (0.4 world Task 16) an own-clock hazard's phase from the scene host's game, or another game's ask for it
            if (packet.State.StartsWith(ClockFollow.Prefix)) {
                ClockFollow.Echo(packet.State.Substring(ClockFollow.Prefix.Length));
                return;
            }

            // (0.5 World B) a grind platform's or junk chute's step in the scene host's game
            if (packet.State.StartsWith(StepFollow.Prefix)) {
                StepFollow.Echo(packet.State.Substring(StepFollow.Prefix.Length));
                return;
            }

            // (0.5 World B, 5d) the scene host's Dust Maze trap layout, or another game's ask for it
            if (packet.State.StartsWith(MazeFollow.Prefix)) {
                MazeFollow.Echo(packet.State.Substring(MazeFollow.Prefix.Length));
                return;
            }

            // (0.7.1) the scene host's biting lily pads, or another game's ask for them
            if (packet.State.StartsWith(LilyTrapFollow.Prefix)) {
                LilyTrapFollow.Echo(packet.State.Substring(LilyTrapFollow.Prefix.Length));
                return;
            }

            // another player set off terrain there (a crumble, a boulder): this game's same object goes too
            if (packet.State.StartsWith(TrapFollow.Prefix)) {
                TrapFollow.Echo(packet.State.Substring(TrapFollow.Prefix.Length));
                return;
            }
            // another player struck a bench bell there: this game's swings and rings the same way
            if (packet.State.StartsWith(BenchBells.Prefix)) {
                BenchBells.Echo(packet.State.Substring(BenchBells.Prefix.Length));
                return;
            }
            // another player's body set off a box that brings things out (Bone_10's Bone Crawler): this game's goes too
            if (packet.State.StartsWith(ContactFollow.Prefix)) {
                ContactFollow.Echo(packet.State.Substring(ContactFollow.Prefix.Length));
                return;
            }
            // (0.7.1 looks) the Lava Challenge's platform came up under another player: a picture of it here
            if (packet.State.StartsWith(LavaPlatform.Prefix)) {
                LavaPlatform.Echo(packet.State.Substring(LavaPlatform.Prefix.Length));
                return;
            }
            // (0.7 looks) another player's hero came into a weaver heat lamp there, or left it: this game's lights or dims
            if (packet.State.StartsWith(LampFollow.Prefix)) {
                LampFollow.Echo(packet.State.Substring(LampFollow.Prefix.Length));
                return;
            }
            // (0.7.2) the scene host's game drew a world rumble or a dust storm: this game starts the same one
            if (packet.State.StartsWith(RumbleFollow.Prefix)) {
                RumbleFollow.Echo(packet.State.Substring(RumbleFollow.Prefix.Length));
                return;
            }
            // (0.7.2) a noise in another game startled Garmond there: he is startled here too
            if (packet.State.StartsWith(StartleFollow.Prefix)) {
                StartleFollow.Echo(packet.State.Substring(StartleFollow.Prefix.Length));
                return;
            }
            // (0.7.1) a talk with a copy of Garmond or the resting Song Knight, or his scene host's state
            if (packet.State.StartsWith(CopyTalkRule.Prefix)) {
                CopyTalk.Echo(packet.State.Substring(CopyTalkRule.Prefix.Length));
                return;
            }
            // (0.7.4) the Pinstress in the snow: how she is in her own game, or another player's talk with her
            if (packet.State.StartsWith(PinstressRule.Prefix)) {
                PinstressTalk.Echo(packet.State.Substring(PinstressRule.Prefix.Length));
                return;
            }
            // (0.7.1) another player's talk brought Lace's Silk Heart out there: this game's comes out too
            if (packet.State == HeartRooms.BossGone) {
                HeartRooms.WardGone();
                return;
            }

            // (0.7.2) another player's ride to Lace's tower went: this game's hero at the lift goes too
            if (packet.State == LaceLift.Prefix) {
                LaceLift.Echo();
                return;
            }

            if (packet.State == LaceHeart.Prefix) {
                LaceHeart.Echo();
                return;
            }
            // (0.7 looks) the scene host's game broke a breakable tile there: this game's breaks the same way
            if (packet.State.StartsWith(SmashFollow.Prefix)) {
                SmashFollow.Echo(packet.State.Substring(SmashFollow.Prefix.Length));
                return;
            }
            // (0.7.1 world) a player who came in asks for the props broken there, and the answer to this game's ask
            if (packet.State.StartsWith(BrokenProps.AskPrefix)) {
                BrokenProps.Asked(packet.Scene, packet.State.Substring(BrokenProps.AskPrefix.Length));
                SubsRise.Asked();
                EggBreaks.Asked(packet.Scene);
                return;
            }
            // (0.7.3) a jelly egg broke in another game, or had before this player came in
            if (packet.State.StartsWith(EggBreaks.Prefix)) {
                EggBreaks.Heard(packet.Scene, packet.State.Substring(EggBreaks.Prefix.Length), late: false);
                return;
            }
            if (packet.State.StartsWith(EggBreaks.TellPrefix)) {
                EggBreaks.Heard(packet.Scene, packet.State.Substring(EggBreaks.TellPrefix.Length), late: true);
                return;
            }
            if (BreakDraws.Heard(packet.Scene, packet.State)) return;
            if (SharedPicks.Heard(packet.Scene, packet.State)) return;  // (0.7.4)
            if (packet.State.StartsWith(RockBreaks.Prefix)) {
                RockBreaks.Received(packet.Scene, packet.State.Substring(RockBreaks.Prefix.Length));
                return;
            }
            if (packet.State.StartsWith(BrokenProps.NewsPrefix)) {
                BrokenProps.Heard(packet.Scene, packet.State.Substring(BrokenProps.NewsPrefix.Length));
                return;
            }
            // (0.7.3) a fall made an airship anew in another game
            if (packet.State.StartsWith(ShipsBack.Prefix)) {
                ShipsBack.Heard(packet.Scene, packet.State.Substring(ShipsBack.Prefix.Length));
                return;
            }
            // (0.7.3) another player rested at a bench
            if (packet.State == BenchRests.Prefix) {
                BenchRests.Heard(packet.Scene);
                return;
            }
            // (0.7.3) a submarine rose in another game
            if (packet.State.StartsWith(SubsRise.Prefix)) {
                SubsRise.Heard(packet.Scene, packet.State.Substring(SubsRise.Prefix.Length));
                return;
            }
            if (packet.State.StartsWith(BrokenProps.TellPrefix)) {
                BrokenProps.Told(packet.State.Substring(BrokenProps.TellPrefix.Length));
                return;
            }
            // (0.7 sounds A) another player opened a dock pipe trapdoor there: this game's opens the same way
            if (packet.State.StartsWith(TrapdoorFollow.Prefix)) {
                TrapdoorFollow.Echo(packet.State.Substring(TrapdoorFollow.Prefix.Length));
                return;
            }
            // another player pressed a pressure plate there (Dock_15's steam door): this game's goes down too
            if (packet.State.StartsWith(PlateFollow.Prefix)) {
                PlateFollow.Echo(packet.State.Substring(PlateFollow.Prefix.Length));
                return;
            }
            // (0.7.3) the scene host's Health Cocoon stirs: this game's too
            if (packet.State.StartsWith(CocoonFollow.Prefix)) {
                CocoonFollow.Echo(packet.Scene, packet.State.Substring(CocoonFollow.Prefix.Length));
                return;
            }
            // (0.7.3) a saltspore was set off in another game there: this game's bursts too
            if (packet.State.StartsWith(SporeFollow.Prefix)) {
                SporeFollow.Echo(packet.Scene, packet.State.Substring(SporeFollow.Prefix.Length));
                return;
            }
            // (0.7 hits) another player stepped into a waiting Mite Trap: it springs here, if this game runs it
            if (packet.State.StartsWith(MiteTrapFollow.Prefix)) {
                MiteTrapFollow.Echo(packet.State.Substring(MiteTrapFollow.Prefix.Length));
                return;
            }
            // (0.7.1 looks, S20) another player held in a Mite Trap, or let go: the trap here shuts on it
            if (packet.State.StartsWith(MiteTrapHold.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) MiteTrapHold.Echo(packet.State.Substring(MiteTrapHold.Prefix.Length));
                return;
            }
            // (0.7.3) another player in a Clam Goomba's mouth: the clam shows it here, if this game runs it
            if (packet.State.StartsWith(ClamGrab.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) ClamGrabs.Echo(packet.State.Substring(ClamGrab.Prefix.Length));
                return;
            }
            // (0.7.4) another player held by a Gloomfly, a step of it or its end: the fly here shows it, if this game runs it
            if (packet.State.StartsWith(FlyGrab.Prefix)) {
                if (GameManager.SilentInstance?.sceneName == packet.Scene) FlyGrabs.Echo(packet.State.Substring(FlyGrab.Prefix.Length));
                return;
            }
            // (0.7.1 hits) another player caught by the room's Slab Jailer, or let go: he shows it here, if this game runs him
            if (packet.State.StartsWith(JailerCatch.Prefix)) {
                JailerCatches.Echo(packet.State.Substring(JailerCatch.Prefix.Length));
                return;
            }
            // (0.7.3) another player stuck in the Slab flies' spit, a step of it or its end: its copy here looks the same
            if (packet.State.StartsWith(SpitPicture.Prefix)) {
                SpitPictures.Echo(packet.Scene, packet.State.Substring(SpitPicture.Prefix.Length));
                return;
            }
            // (0.4) another player's hero hidden or shown in its game: its copy here the same
            if (packet.State.StartsWith(HeroHide.Prefix)) {
                HeroHides.Echo(packet.State.Substring(HeroHide.Prefix.Length));
                return;
            }
            if (packet.State.StartsWith(PerformWake.Prefix)) {
                PerformWake.Echo(packet.State.Substring(PerformWake.Prefix.Length));
                return;
            }
            // (0.7 sounds A) another player plays the Needolin here: Mr Mushroom and a thread memory hear it
            if (packet.State.StartsWith(NeedolinHearing.Prefix)) {
                NeedolinHeard.Echo(packet.Scene, packet.State.Substring(NeedolinHearing.Prefix.Length));
                return;
            }
            // (0.7.1 hits) another player taunted here: the scene host's Cogworkers in range turn on them
            if (packet.State.StartsWith(TauntHearing.Prefix)) {
                TauntHeard.Echo(packet.Scene, packet.State.Substring(TauntHearing.Prefix.Length));
                return;
            }

            // the door bells shake in every game but the sender's, the scene host's too
            if (packet.State is DoorBells.Start or DoorBells.Stop) {
                DoorBells.Echo(packet.State);
                return;
            }

            // the scene host's intro reached an echo state: every other game runs it on its own arena
            if (packet.State.StartsWith(ArenaFollower.EchoPrefix)) {
                if (_bosses.FirstOrDefault(e => e.Flag == packet.Flag && e.Scene == packet.Scene) is { } echoed) {
                    ArenaFollower.EchoState(echoed, packet.State.Substring(ArenaFollower.EchoPrefix.Length));
                }

                return;
            }

            // another game's room reached its own end (the Widow's, run where a player rang her shrine): this one too,
            // whichever game is the scene host now
            if (packet.State.StartsWith(RoomEnd.Prefix)) {
                if (_bosses.FirstOrDefault(e => e.Flag == packet.Flag && e.Scene == packet.Scene) is { } ended) {
                    RoomEnd.Follow(ended, packet.State.Substring(RoomEnd.Prefix.Length));
                }

                return;
            }

            // (0.5 enemies B) a fight's start went in another player's game first: the scene host's starts too
            // (0.6 test PC) the server names the game it came from (FollowedStart): that player fights
            if (FollowedStart.TryRead(packet.State, out var starter)) {
                if (clientApi.ClientManager.IsSceneHost) _gate?.FollowOtherStart(packet.Scene, packet.Flag, starter);
                return;
            }

            if (clientApi.ClientManager.IsSceneHost) return;
            if (_bosses.FirstOrDefault(e => e.Flag == packet.Flag && e.Scene == packet.Scene) is { } entry) {
                ArenaFollower.FollowArena(entry, packet.State);
            }
        });

        Marks.Connect(clientApi, mark => sender.SendSingleData(BossPacketId.Mark, mark));
        NeedolinHeard.Connect(clientApi);
        // (coop) A friend's talk: this game's pages and quests go out while connected; theirs come in to the box or the chat
        DialogueHooks.Username = HeroHides.Username;
        DialogueChat.AddMessage = line => clientApi.UiManager.ChatBox.AddMessage(line);
        receiver.RegisterPacketHandler<DialogueMessage>(BossPacketId.Dialogue, message => DialogueChat.Received(message.Body));
        receiver.RegisterPacketHandler<Mark>(BossPacketId.Mark, Marks.Received);
        receiver.RegisterPacketHandler<DropTaken>(BossPacketId.DropTaken, DropShare.Received);
        receiver.RegisterPacketHandler<TollCoins>(BossPacketId.TollCoins, TollFollow.Received);
        receiver.RegisterPacketHandler<GreetingState>(BossPacketId.Greeting, GreetingFollow.Received);
        receiver.RegisterPacketHandler<EchoState>(BossPacketId.Echo, StateEcho.Received);
        receiver.RegisterPacketHandler<FightFrame>(BossPacketId.Fight, FightFollow.Received);

        _gate = new StartGate(clientApi.ClientManager,
            (scene, message) => sender.SendSingleData(BossPacketId.WaitStatus, new WaitStatus { Scene = scene, Message = message }),
            (entry, others, local) => {
                sender.SendSingleData(BossPacketId.FightStarted, new FightStarted {
                    Scene = entry.Scene, Flag = entry.Flag, Fighters = others, SenderFights = local
                });
                _follower.Watch(entry, StartGate.FindFsm(entry.Start));
            });

        // Every game holds its own arena's start from entering the room (or joining in it) until the fight starts there.
        // A scene host change does not arm it again: the fight may be on, and the server keeps it
        clientApi.ClientManager.ConnectEvent += () => {
            _connected = true;
            _wantArm = true;
            Spectate.Leaving = false;
            DialogueChat.Reset();
            Achievements.ItemSharing = () => clientApi.ClientManager.ServerSettings.ItemSharing;  // (0.7.4)
            DialogueHooks.Send = body => sender.SendCollectionData(BossPacketId.Dialogue, new DialogueMessage { Body = body });
            DropShare.Send = (scene, id) => sender.SendCollectionData(BossPacketId.DropTaken, new DropTaken { Scene = scene, Id = id });
            TollFollow.Send = (scene, state) => sender.SendSingleData(BossPacketId.TollCoins, new TollCoins { Scene = scene, State = state });
            GreetingFollow.Send = (scene, fsm, state) =>
                sender.SendCollectionData(BossPacketId.Greeting, new GreetingState { Scene = scene, Fsm = fsm, State = state });
            FightFollow.Send = frame => sender.SendCollectionData(BossPacketId.Fight, frame);
            StateEcho.Send = (scene, path, fsm, state, at, ran) => sender.SendCollectionData(BossPacketId.Echo,
                new EchoState { Scene = scene, Path = path, Fsm = fsm, State = state, ScaleX = at.x, X = at.y, Y = at.z,
                    Ran = (byte) System.Math.Min(ran, byte.MaxValue) });
            StateEcho.SceneHost = () => clientApi.ClientManager.IsSceneHost;
            StateEcho.PlayerObject = id => clientApi.ClientManager.Players
                .FirstOrDefault(p => p.Id == id && p.IsInLocalScene)?.PlayerObject;
            FightFollow.SceneHost = () => clientApi.ClientManager.IsSceneHost;
            sender.SendSingleData(BossPacketId.HeartsOn, new RewardRun { Name = "" });  // (0.7.1) asks for the word
            sender.SendCollectionData(BossPacketId.Rooms, new Revive());  // (0.7.2) asks where the others are
            Ghosts.Reset();
            sender.SendSingleData(BossPacketId.Ghosts, new GhostWord());  // (0.7.4) asks who is dead for good
        };
        clientApi.ClientManager.DisconnectEvent += () => {
            JailerCatches.Alone();
            FlyGrabs.Alone();
            SpitPictures.Clear();
            _connected = false;
            HeartRooms.Told("");
            Ghosts.Reset();
            GhostMusic.Reset();
            DialogueHooks.Send = null;
            DropShare.Send = null;
            TollFollow.Send = null;
            GreetingFollow.Send = null;
            StateEcho.Send = null;
            StateEcho.Left(null);
            FightFollow.Send = null;
            FightFollow.SceneHost = null;
            DropShare.Reset();
            DialogueChat.Reset();
            StartGate.ForgetRoom();
            BossGates.Room(null);
            StartGate.Loaded.Clear();
            _gate.Disarm();
            _follower.Stop();
            _cutscenes?.Stop();
            _wantArm = false;
            _spectate.OnDisconnect();
        };
        // Played alone (no SSMP connection) there is nobody to wait for: no gate, which needs the connection's names.
        // The room's entries are set at once, so a start before the first look arms the gate (StartGate.ArmOnStart)
        SceneManager.activeSceneChanged += (_, next) => {
            StrayConches.SceneChanged();
            RoomAgain.SceneChanged(next.name, _roomEnd);
            GhostZones.SceneChanged();
            GhostMusic.SceneChanged();
            _spectate.OnRoom(next.name);
            _gate.Disarm();
            StartGate.Loaded.Clear();
            _readySent = null;
            _follower.Stop();
            _wantArm = !PlaysAlone();
            StartGate.Unarmed = _wantArm ? Unarmed(next.name) : null;
            BossGates.Room(StartGate.Unarmed?.Entries);
        };

        Logger.Info($"BossRule client add-on registered ({_bosses.Count} bosses)");
    }

    /// <summary>
    /// Once per frame, from the plugin.
    /// </summary>
    public void Tick() {
        if (_gate == null) return;

        // A start that came first armed the gate itself; a join in a room sets the room's entries here
        if (_wantArm && StartGate.Armed != null) _wantArm = false;
        if (_wantArm && StartGate.Unarmed == null && GameManager.SilentInstance is { } gm) {
            StartGate.Unarmed = Unarmed(gm.sceneName);
            BossGates.Room(StartGate.Unarmed?.Entries);
        }

        // A boss usually lives in its own scene, loaded a moment after the room: keep looking for its start
        if (_wantArm && Time.unscaledTime >= _nextArmTry) {
            _nextArmTry = Time.unscaledTime + 0.5f;
            TryArm();
        }

        if (_connected && Time.unscaledTime >= _nextReadyLook) {
            _nextReadyLook = Time.unscaledTime + 0.25f;
            SayReady();
        }

        _gate.Tick();
        StartGate.EndWaiting();
        _follower!.Tick();
        if (_connected) _cutscenes!.Tick();
        if (_connected) _roomEnd!.Tick(_bosses, GameManager.SilentInstance?.sceneName);
        _spectate!.Tick();
        GroundBells.Tick();
        GroundPins.Tick();
        BreakDraws.Tick();
        SharedPicks.Tick(_connected);
        NpcPlaces.Tick(_connected);
        if (_connected) BrokenProps.Tick();
        if (_connected) ShipsBack.Tick();
        if (_connected) SubsRise.Tick();
        if (_connected) TownFarewell.Tick();
        BenchRests.Tick();
        QuietClean.Tick();
        SubsRise.LeaveTick();
        StrayConches.Tick();
        DirectorTakeover.Tick();
        MultiHits.Tick();
        ArenaWins.Tick();
        if (_connected) SlabCrests.Tick();
        if (_connected) SlabFights.Tick();
        ArenaAhead.Tick();
        ArenaHold.Tick();
        LavaHold.Tick();
        LaceLift.Tick();
        ArenaGates.Tick();
        BossGates.Tick();
        ArenaWaves.Tick();
        if (_connected) FreeStarts.Tick();
        if (_connected) TrapFollow.Tick();
        if (_connected) ClockFollow.Tick();
        if (_connected) LavaPlatform.Tick();
        SkyFollow.Tick(_connected);  // out of a session too: a timer held as the connection went draws again
        LiftPictures.Tick();  // out of a session too: a picture up as the connection went still goes
        FleaPictures.Tick();  // the same
        JailerCatches.Tick();  // out of a session too: a hero held as the connection went is still carried off or let go
        ClamGrabs.Tick();  // the same
        FlyGrabs.Tick();  // the same
        MiteTrapHold.Tick();  // out of a session too: a hero held as the connection went is let go
        if (_connected) AngelGrabEnd.Tick();
        if (_connected) StepFollow.Tick();
        if (_connected) MazeFollow.Tick();
        if (_connected) PodFollow.Tick();
        LaceHeart.Tick();
        if (_connected) LilyTrapFollow.Tick();
        if (_connected) CopyTalk.Tick();
        if (_connected) PinstressTalk.Tick();
        if (_connected) BenchBells.Tick();
        HiddenAreas.Tick(_connected);
        if (_connected) TollFollow.Tick();
        if (_connected) PerformWake.Tick();
        if (_connected) NeedolinHeard.Tick();
        if (_connected) HeroHides.Tick();
        GhostZones.Tick();  // out of a session too: the zones a ghost was in let it go
        if (_connected) GhostSights.Tick(Ghosts.Client!);
        if (_connected) GhostMusic.Tick();
    }

    /// <summary>
    /// Whether this game plays without an SSMP connection, so holds no boss start: alone, SSMP's client has no name,
    /// and the gate threw on every frame and on every start, so no listed boss of a solo save ever started.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public bool PlaysAlone() => !_connected;

    /// <summary>
    /// (0.7.2) Whether SSMP would throw on a send or on this player's name now: played alone, or as the connection goes
    /// (its status changes before DisconnectEvent runs).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // solo_follows' twin switches it off with a patch
    public bool Offline() => !_connected || _net?.IsConnected != true;

    /// <summary>
    /// Whether this game is in an SSMP session (the mark key works only then).
    /// </summary>
    public bool Connected => _connected;

    /// <summary>
    /// (coop) The gate and a room's catalog entries for StartGate.Unarmed, or null for a room without one (or before the
    /// save is loaded).
    /// </summary>
    private (StartGate, IReadOnlyList<BossEntry>)? Unarmed(string scene) {
        if (_gate == null || PlayerData.instance == null) return null;
        var candidates = BossCatalog.Candidates(_bosses, scene, PlayerData.instance.GetBool, BeatenTest.Saved);
        return candidates.Count == 0 ? null : (_gate, candidates);
    }

    /// <summary>
    /// (coop) Once this game's gate is armed and every body of its boss is here (its boss scene loaded), tell the others
    /// in the room, so the game that runs the boss can hold the fight's start for it.
    /// </summary>
    private void SayReady() {
        if (StartGate.Armed?.Entry is not { } entry || _readySent == entry.Scene) return;
        if (!entry.Boss.Split('|').All(body => SceneObjects.Named(body).Any())) return;
        _readySent = entry.Scene;
        _sendReady?.Invoke(entry.Scene);
        Debug.Log($"[BossRule] This game has {entry.Boss} ({entry.Flag}): told the room");
    }

    private void TryArm() {
        var gm = GameManager.SilentInstance;
        if (gm == null || PlayerData.instance == null) return;

        // A room can hold two entries (a black-threaded variant, a rematch): the best one whose start is there
        var candidates = BossCatalog.Candidates(_bosses, gm.sceneName, PlayerData.instance.GetBool, BeatenTest.Saved);
        if (candidates.Count == 0) {
            _wantArm = false;
            return;
        }

        foreach (var entry in candidates) {
            if (entry.Start.Kind == "battleScene") {
                if (StartGate.FindBattle(entry.Start) is not { } battle) continue;
                _gate!.Arm(entry, null, battle);
            } else {
                if (StartGate.FindFsm(entry.Start) is not { } fsm) continue;
                _gate!.Arm(entry, fsm, null);
            }

            _wantArm = false;
            return;
        }
    }
}
