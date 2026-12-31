using System.IO;
using BepInEx;
using HarmonyLib;
using HutongGames.PlayMaker;
using SSMP.Api.Client;
using SSMP.Api.Server;
using Trigger2dEvent = HutongGames.PlayMaker.Actions.Trigger2dEvent;

namespace BossRule;

/// <summary>
/// Bosses wait until every player is in the arena; a player who dies in a boss fight watches until it is won or
/// everyone is down. Registers BossRule's SSMP client and server add-ons, which every player must have.
/// </summary>
[BepInPlugin("bossrule", "BossRule", BossRulePlugin.Version)]
[BepInDependency(SSMP.SSMPPlugin.Id)]
public class BossRulePlugin : BaseUnityPlugin {
    /// <summary>
    /// The co-op zip's version (make_release.py builds no other), sent as BossRule's add-on version at login: SSMP's
    /// server refuses a friend whose version differs, since synced values travel as positions in a list built into
    /// the mod.
    /// </summary>
    internal const string Version = "0.7.4";

    private BossRuleClientAddon? _client;

    private void Awake() {
        var folder = Path.GetDirectoryName(Info.Location)!;
        var catalog = Path.Combine(folder, "bosses.json");
        var bosses = File.Exists(catalog) ? BossCatalog.Load(File.ReadAllText(catalog)) : [];
        var cutsceneCatalog = Path.Combine(folder, "cutscenes.json");
        var cutscenes = File.Exists(cutsceneCatalog) ? CutsceneCatalog.Load(File.ReadAllText(cutsceneCatalog)) : [];
        _client = new BossRuleClientAddon(bosses, cutscenes);
        ClientAddon.RegisterAddon(_client);
        ServerAddon.RegisterAddon(new BossRuleServerAddon(cutscenes));
        Marks.Init(Config, Logger, folder);
        FriendMarkers.Init(Config);

        var harmony = new Harmony("bossrule");
        harmony.Patch(AccessTools.Method(typeof(Fsm), nameof(Fsm.ProcessEvent), [typeof(FsmEvent), typeof(FsmEventData)]),
            prefix: new HarmonyMethod(typeof(StartGate), nameof(StartGate.ProcessEventPrefix)));
        // (0.7.4) a start a boss hears by name (the rest at Bonetown's bench) while the boss is off here (OffStart)
        harmony.Patch(AccessTools.Method(typeof(EventRegister), nameof(EventRegister.SendEvent), [typeof(int), typeof(UnityEngine.GameObject)]),
            prefix: new HarmonyMethod(typeof(StartGate), nameof(StartGate.RegisterPrefix)));
        // (0.7.2) a boss room's gates wait, open, for this game's own hero (BossGates)
        harmony.Patch(AccessTools.Method(typeof(Fsm), nameof(Fsm.ProcessEvent), [typeof(FsmEvent), typeof(FsmEventData)]),
            prefix: new HarmonyMethod(typeof(BossGates), nameof(BossGates.ProcessEventPrefix)));
        // (0.7.1 hits) a boss scene's loader destroyed before its scene loaded no longer ends the next room load (DeadLoads)
        harmony.Patch(AccessTools.Method(typeof(SceneAdditiveLoadConditional), "Unload",
                [typeof(UnityEngine.SceneManagement.Scene), typeof(System.Collections.Generic.List<UnityEngine.ResourceManagement
                    .AsyncOperations.AsyncOperationHandle<UnityEngine.ResourceManagement.ResourceProviders.SceneInstance>>)]),
            prefix: new HarmonyMethod(typeof(SceneLoaders), nameof(SceneLoaders.DropDestroyed)));
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => SceneLoaders.DropDestroyed();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => CutsceneFollower.PartLoaded();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += BreakDraws.SceneLoaded;
        SharedPicks.Patch(harmony);  // (0.7.4) a room's scripts pick the same in every game
        // (coop) the Lava Challenge's door waits up to WaitRule.RoomWaitS for every hero in its room (LavaHold)
        harmony.Patch(AccessTools.Method(typeof(Fsm), nameof(Fsm.ProcessEvent), [typeof(FsmEvent), typeof(FsmEventData)]),
            prefix: new HarmonyMethod(typeof(LavaHold), nameof(LavaHold.ProcessEventPrefix)));
        // (0.5 World B) a game that is not its room's scene host leaves the grind platforms' and junk chutes' steps to
        // the scene host's words (StepFollow)
        harmony.Patch(AccessTools.Method(typeof(Fsm), nameof(Fsm.ProcessEvent), [typeof(FsmEvent), typeof(FsmEventData)]),
            prefix: new HarmonyMethod(typeof(StepFollow), nameof(StepFollow.ProcessEventPrefix)));
        // (0.5 World B, 5d) the Dust Maze controller's trap picks, kept for its layout (MazeFollow)
        // (0.7 sounds A) a trap plate waits for every player in the room before it comes back up (PlateClears)
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.GetDistance), "DoGetDistance"),
            postfix: new HarmonyMethod(typeof(PlateClear), nameof(PlateClear.Postfix)));
        // (0.7.4) a catch the other player has just handed in pays nothing: the mansion's attendant goes on (MansionBoards)
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.RespondToCurrencyCounterEvents), "OnEnter"),
            postfix: new HarmonyMethod(typeof(MansionBoards), nameof(MansionBoards.CounterPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.GetRandomChild), "OnEnter"),
            postfix: new HarmonyMethod(typeof(VinePicks), nameof(VinePicks.Postfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.SelectRandomString), "OnEnter"),
            postfix: new HarmonyMethod(typeof(VinePicks), nameof(VinePicks.TendrilPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.GetRandomChildSceneSeed), "OnEnter"),
            postfix: new HarmonyMethod(typeof(MazeFollow), nameof(MazeFollow.PickPostfix)));
        // (coop) an ordinary arena a hero walks into waits up to WaitRule.RoomWaitS for every hero in its room, before the
        // others (ArenaWaves' and ArenaStarts' sends check that it ran)
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.StartBattle)),
            prefix: new HarmonyMethod(typeof(ArenaHold), nameof(ArenaHold.StartBattlePrefix)) { priority = Priority.First });
        // (0.7.1 hits, S31) and one whose Start Range plays its intro first (Hang_04)
        harmony.Patch(AccessTools.Method(typeof(Trigger2dEvent), nameof(Trigger2dEvent.DoTriggerEnter2D)),
            prefix: new HarmonyMethod(typeof(ArenaHold), nameof(ArenaHold.RangePrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), "OnTriggerEnter2D"),
            prefix: new HarmonyMethod(typeof(ArenaHold), nameof(ArenaHold.TriggerPrefix)),
            finalizer: new HarmonyMethod(typeof(ArenaHold), nameof(ArenaHold.TriggerFinalizer)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.StartBattle)),
            prefix: new HarmonyMethod(typeof(StartGate), nameof(StartGate.StartBattlePrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.DoEndBattle)),
            prefix: new HarmonyMethod(typeof(ArenaWins), nameof(ArenaWins.EndPrefix)));
        // 0.5.1 world A: a player back in Slab_16 mid cloakless fight meets that fight again (SlabCrests)
        harmony.Patch(AccessTools.PropertyGetter(typeof(HutongGames.PlayMaker.Actions.CheckIfCrestEquipped), "IsTrue"),
            prefix: new HarmonyMethod(typeof(SlabCrests), nameof(SlabCrests.EntryPrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.StartBattle)),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.StartBattlePrefix)));
        // (coop) an ordinary arena started here by this game's own act starts in every game in its room (2026-11-20)
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.StartBattle)),
            prefix: new HarmonyMethod(typeof(ArenaStarts), nameof(ArenaStarts.StartBattlePrefix)),
            postfix: new HarmonyMethod(typeof(ArenaStarts), nameof(ArenaStarts.StartBattlePostfix)));
        // (coop) each game shuts an ordinary arena's gates only as its own hero walks in (2026-11-20)
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.LockInBattle)),
            prefix: new HarmonyMethod(typeof(ArenaGates), nameof(ArenaGates.LockPrefix)),
            postfix: new HarmonyMethod(typeof(ArenaAhead), nameof(ArenaAhead.LockPostfix)));
        harmony.Patch(AccessTools.Method(typeof(Gate), nameof(Gate.ForceClose)),
            prefix: new HarmonyMethod(typeof(ArenaGates), nameof(ArenaGates.GateClosePrefix)));
        // (coop, 0.7) its waves' children are noted as the room loads, for those that leave unfought (ArenaLeft)
        harmony.Patch(AccessTools.Method(typeof(BattleScene), "Awake"),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.AwakePrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), "StartWave"),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.StartWavePrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.WaveEnd)),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.WaveEndPrefix)));
        // (coop, 0.4) a wave started while following lost its start; given again at the takeover (ArenaWaves.WakeLost)
        harmony.Patch(AccessTools.Method(typeof(BattleWave), nameof(BattleWave.WaveStarted)),
            postfix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.WaveStartedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.Trigger2dEvent),
                nameof(HutongGames.PlayMaker.Actions.Trigger2dEvent.DoTriggerStay2D)),
            prefix: new HarmonyMethod(typeof(GroundBells), nameof(GroundBells.TriggerStayPrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.SendEventByName),
                nameof(HutongGames.PlayMaker.Actions.SendEventByName.OnEnter)),
            postfix: new HarmonyMethod(typeof(MultiHits), nameof(MultiHits.SentPostfix)));
        harmony.Patch(AccessTools.Method(typeof(PlayMakerFSM), "OnDisable"),
            prefix: new HarmonyMethod(typeof(TrapFollow), nameof(TrapFollow.DisablePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.Wait), "OnUpdate"),
            prefix: new HarmonyMethod(typeof(TrapFollow), nameof(TrapFollow.WaitPrefix)));
        // 0.4 world Task 16: a followed lava hazard takes the scene host's flip
        harmony.Patch(AccessTools.Method(typeof(RandomlyFlipScale), nameof(RandomlyFlipScale.ApplyScale)),
            prefix: new HarmonyMethod(typeof(ClockFollow), nameof(ClockFollow.FlipPrefix)));
        // (0.7.1 looks) the Citadel's metronome platforms swing as the scene host's do
        harmony.Patch(AccessTools.Method(typeof(TimedTicker), "Tick"),
            prefix: new HarmonyMethod(typeof(ClockFollow), nameof(ClockFollow.TickPrefix)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(TimedTicker), nameof(TimedTicker.TickDelay)),
            postfix: new HarmonyMethod(typeof(ClockFollow), nameof(ClockFollow.DelayPostfix)));
        // (0.7 sounds A) a dock pipe trapdoor opened here opens in every game in its room (TrapdoorFollow)
        harmony.Patch(AccessTools.Method(typeof(Trapdoor), "InternalOpenDoor"),
            postfix: new HarmonyMethod(typeof(TrapdoorFollow), nameof(TrapdoorFollow.OpenPostfix)));
        // (0.7.3) and stays open while another player stands in it (TrapdoorHold)
        harmony.Patch(AccessTools.Method(typeof(Trapdoor), "OnEnable"),
            postfix: new HarmonyMethod(typeof(TrapdoorHold), nameof(TrapdoorHold.EnablePostfix)));
        // (0.7 looks) a weaver heat lamp lit by a hero in one game lights in every game in its room (LampFollow)
        harmony.Patch(AccessTools.Method(typeof(WeaverHeatLamp), "OnAppearTriggerState"),
            prefix: new HarmonyMethod(typeof(LampFollow), nameof(LampFollow.ChangePrefix)));
        // (0.7.2) the world's random rumbles and Coral_11's dust storms start together in every game in a room (RumbleFollow)
        harmony.Patch(AccessTools.Method(typeof(WorldRumbleManager), "DoRumbles"),
            postfix: new HarmonyMethod(typeof(RumbleFollow), nameof(RumbleFollow.LoopPostfix)));
        harmony.Patch(AccessTools.Method(typeof(WorldRumbleManager), "DoNewRumble"),
            prefix: new HarmonyMethod(typeof(RumbleFollow), nameof(RumbleFollow.DrawPrefix)),
            postfix: new HarmonyMethod(typeof(RumbleFollow), nameof(RumbleFollow.DrawPostfix)));
        // (0.7.2) Garmond after his spar or his help is startled in every game in the room (StartleFollow)
        harmony.Patch(AccessTools.Method(typeof(NoiseResponder), "OnNoiseStarted"),
            prefix: new HarmonyMethod(typeof(StartleFollow), nameof(StartleFollow.NoisePrefix)));
        harmony.Patch(AccessTools.Method(typeof(NoiseResponder), "OnEnable"),
            postfix: new HarmonyMethod(typeof(StartleFollow), nameof(StartleFollow.OutPostfix)));
        // (0.7.1) Lace's corpse's talk in one game brings her Silk Heart out in every game in its room (LaceHeart)
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.SendEventToRegister), "OnEnter"),
            prefix: new HarmonyMethod(typeof(LaceHeart), nameof(LaceHeart.AppearPrefix)));
        // (0.7.2) the lift to Lace's tower waits for every player, then takes them all up (LaceLift)
        harmony.Patch(AccessTools.Method(typeof(PlayMakerNPC), "SendEvent", [typeof(string)]),
            prefix: new HarmonyMethod(typeof(LaceLift), nameof(LaceLift.PressPrefix)));
        // (0.7.1) a boss whose Silk Heart a player is taking is not loaded again for a player who comes in (HeartRooms)
        harmony.Patch(AccessTools.Method(typeof(SceneAdditiveLoadConditional), "TryTestLoad"),
            prefix: new HarmonyMethod(typeof(HeartRooms), nameof(HeartRooms.TestPrefix)));
        // (0.7.1) a player who lost Garmond's spar hears his line for it from the copy too (CopyTalk)
        harmony.Patch(AccessTools.Method(typeof(RespawnMarker), nameof(RespawnMarker.RespawnedHere)),
            postfix: new HarmonyMethod(typeof(CopyTalk), nameof(CopyTalk.WokePostfix)));
        harmony.Patch(AccessTools.Method(typeof(ActivateChildrenOnContact), "OnTriggerEnter2D"),
            postfix: new HarmonyMethod(typeof(ContactFollow), nameof(ContactFollow.EnterPostfix)));
        // (0.7 looks) a breakable tile (the Last Judge's gate posts) breaks as the scene host's game breaks it
        harmony.Patch(AccessTools.Method(typeof(SmashableTile), "OnTriggerEnter2D"),
            prefix: new HarmonyMethod(typeof(SmashFollow), nameof(SmashFollow.EnterPrefix)),
            postfix: new HarmonyMethod(typeof(SmashFollow), nameof(SmashFollow.EnterPostfix)));
        harmony.Patch(AccessTools.Method(typeof(SmashableTile), "SetSmashed"),
            prefix: new HarmonyMethod(typeof(SmashFollow), nameof(SmashFollow.DrawPrefix)),
            postfix: new HarmonyMethod(typeof(SmashFollow), nameof(SmashFollow.DrawPostfix)));
        // (0.7.1 sounds B) a breakable's pieces (Dock_04's barrel lava rocks) fly and hide the same way in every game
        harmony.Patch(AccessTools.Method(typeof(Breakable), "FlingDebrisPart"),
            prefix: new HarmonyMethod(typeof(BreakDraws), nameof(BreakDraws.FlingPrefix)),
            postfix: new HarmonyMethod(typeof(BreakDraws), nameof(BreakDraws.FlingPostfix)));
        // (0.7.1 world) what such a rock breaks is the scene host's word
        harmony.Patch(AccessTools.Method(typeof(Breakable), nameof(Breakable.Hit)),
            prefix: new HarmonyMethod(typeof(RockBreaks), nameof(RockBreaks.HitPrefix)),
            postfix: new HarmonyMethod(typeof(RockBreaks), nameof(RockBreaks.HitPostfix)));
        harmony.Patch(AccessTools.Method(typeof(Breakable), nameof(Breakable.Break)),
            postfix: new HarmonyMethod(typeof(BreakDraws), nameof(BreakDraws.WokePostfix)));
        // (0.7.1 world) a prop that broke in one game only is named to the others
        harmony.Patch(AccessTools.Method(typeof(Breakable), nameof(Breakable.Break)),
            prefix: new HarmonyMethod(typeof(BrokenProps), nameof(BrokenProps.BreakPrefix)),
            postfix: new HarmonyMethod(typeof(BrokenProps), nameof(BrokenProps.BreakPostfix)));
        // (0.7.3) a jelly egg that breaks in one game breaks in the others too
        harmony.Patch(AccessTools.Method(typeof(TouchBreak), "Break"),
            postfix: new HarmonyMethod(typeof(EggBreaks), nameof(EggBreaks.BreakPostfix)));
        // (0.7.3) an airship that flies to and fro is in the same place in every game
        harmony.Patch(AccessTools.Method(typeof(AirshipControl), "MoveRoutine"),
            prefix: new HarmonyMethod(typeof(ShipClocks), nameof(ShipClocks.MovePrefix)));
        // (0.7.3) an airship that a fall makes anew in one game comes back in the others too
        harmony.Patch(AccessTools.Method(typeof(HazardRespawnRestore), "OnPrePositionInstance"),
            postfix: new HarmonyMethod(typeof(ShipsBack), nameof(ShipsBack.RemadePostfix)));
        // (0.7.3) a submarine that rises for one player rises in the others' games too
        harmony.Patch(AccessTools.Method(typeof(PirateSubControl), "OnTriggerEventEntered"),
            prefix: new HarmonyMethod(typeof(SubsRise), nameof(SubsRise.RisePrefix)),
            postfix: new HarmonyMethod(typeof(SubsRise), nameof(SubsRise.RisePostfix)));
        // (0.7.3) and Bay_Armada's submersible leaves once every player has walked on
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.TriggerEnterEventSubscribe), "SendEnteredEvent"),
            prefix: new HarmonyMethod(typeof(SubsRise), nameof(SubsRise.WalksOnPrefix)));
        harmony.Patch(AccessTools.Method(typeof(Breakable), nameof(Breakable.SetAlreadyBroken)),
            postfix: new HarmonyMethod(typeof(BreakDraws), nameof(BreakDraws.WokePostfix)));
        harmony.Patch(AccessTools.Method(typeof(TempPressurePlate), "PreActivate"),
            postfix: new HarmonyMethod(typeof(PlateFollow), nameof(PlateFollow.PreActivatePostfix)));
        harmony.Patch(AccessTools.Method(typeof(TrapPressurePlate), "OnInsideStateChanged"),  // 0.5 world B: Slab_13's spike plates
            prefix: new HarmonyMethod(typeof(PlateFollow), nameof(PlateFollow.TrapInsidePrefix)),
            postfix: new HarmonyMethod(typeof(PlateFollow), nameof(PlateFollow.TrapInsidePostfix)));
        harmony.Patch(AccessTools.Method(typeof(HealthCocoon), "Animate"),  // 0.7.3: a Health Cocoon's stirring
            postfix: new HarmonyMethod(typeof(CocoonFollow), nameof(CocoonFollow.AnimatePostfix)));
        harmony.Patch(AccessTools.Method(typeof(Saltspore), "TriggerExplode"),  // 0.7.3: a saltspore set off
            prefix: new HarmonyMethod(typeof(SporeFollow), nameof(SporeFollow.TriggerPrefix)),
            postfix: new HarmonyMethod(typeof(SporeFollow), nameof(SporeFollow.TriggerPostfix)));
        harmony.Patch(AccessTools.Method(typeof(TrackTriggerObjects), "OnTriggerEnter2D"),  // 0.7 hits: a player steps into a Mite Trap
            postfix: new HarmonyMethod(typeof(MiteTrapFollow), nameof(MiteTrapFollow.EnterPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), nameof(HeroController.TakeDamage)),  // 0.7.1 looks: its copied snap holds
            prefix: new HarmonyMethod(typeof(MiteTrapHold), nameof(MiteTrapHold.TakeDamagePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HeroSlabCapture), nameof(HeroSlabCapture.ApplyCaptured)),  // 0.7.1 hits: past it a catch ends in the Slab
            postfix: new HarmonyMethod(typeof(JailerCatches), nameof(JailerCatches.AppliedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(BellShrineGateLock), nameof(BellShrineGateLock.StartedPlaying)),
            postfix: new HarmonyMethod(typeof(DoorBells), nameof(DoorBells.StartedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(BellShrineGateLock), nameof(BellShrineGateLock.StoppedPlaying)),
            postfix: new HarmonyMethod(typeof(DoorBells), nameof(DoorBells.StoppedPostfix)));
        // 0.7 sounds A (E1, E6): Mr Mushroom and a small thread memory hear the other players' Needolin
        harmony.Patch(AccessTools.Method(typeof(HeroPerformanceRegion), nameof(HeroPerformanceRegion.GetAffectedState)),
            postfix: new HarmonyMethod(typeof(NeedolinHeard), nameof(NeedolinHeard.AffectedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HeroPerformanceRegion),
                nameof(HeroPerformanceRegion.GetAffectedStateWithRadius)),
            postfix: new HarmonyMethod(typeof(NeedolinHeard), nameof(NeedolinHeard.AffectedRadiusPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.CheckTrackTriggerCount),
                nameof(HutongGames.PlayMaker.Actions.CheckTrackTriggerCount.CheckCount)),
            postfix: new HarmonyMethod(typeof(NeedolinHeard), nameof(NeedolinHeard.CountPostfix)));
        // 0.7.1 hits: this game's hero taunted (DID TAUNT), told to the room for the scene host's Cogworkers
        harmony.Patch(AccessTools.Method(typeof(EventRegister), nameof(EventRegister.SendEvent), [typeof(int), typeof(UnityEngine.GameObject)]),
            prefix: new HarmonyMethod(typeof(AngelGrabEnd), nameof(AngelGrabEnd.CatchPrefix)),  // 0.7.3: no lens catches a downed hero
            postfix: new HarmonyMethod(typeof(TauntHeard), nameof(TauntHeard.SendPostfix)));
        // 0.5.1 world B: a game that follows another's choice of Grand Mother Silk's ending reads none of its own presses
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.ListenForDreamNail), "OnUpdate"),
            prefix: new HarmonyMethod(typeof(CutsceneFollower), nameof(CutsceneFollower.InputPrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.ListenForCast), "OnUpdate"),
            prefix: new HarmonyMethod(typeof(CutsceneFollower), nameof(CutsceneFollower.InputPrefix)));
        // 0.4 world Task 17: a followed heart's reward is its leader's (CutsceneFollower.Reward)
        harmony.Patch(AccessTools.Method(typeof(HeroController), nameof(HeroController.AddToMaxSilkRegen)),
            prefix: new HarmonyMethod(typeof(CutsceneFollower), nameof(CutsceneFollower.RewardPrefix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), "Die", [typeof(bool), typeof(HeroController.DeathTypes)]),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.DiePrefix)));
        // The game heads for the main menu (the player's quit, or SSMP after a lost connection): a watcher does not die
        harmony.Patch(AccessTools.Method(typeof(UIManager), nameof(UIManager.ReturnToMainMenu)),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.QuitPrefix)));
        harmony.Patch(AccessTools.Method(typeof(GameManager), nameof(GameManager.ReturnToMainMenu)),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.LeavingPrefix)));
        harmony.Patch(AccessTools.Method(typeof(CollectableItemPickup), nameof(CollectableItemPickup.SetItem)),
            postfix: new HarmonyMethod(typeof(DropShare), nameof(DropShare.SetItemPostfix)));
        BodyShare.Patch(harmony);  // (0.7.4) one item from one body
        MorselShare.Patch(harmony);
        harmony.Patch(AccessTools.Method(typeof(PersistentEnemyItemDrop), "DropItem"),
            postfix: new HarmonyMethod(typeof(DropShare), nameof(DropShare.DropItemPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.CollectableItemCollect), "DoAction"),
            postfix: new HarmonyMethod(typeof(DropShare), nameof(DropShare.CollectPostfix)));
        harmony.Patch(AccessTools.Method(typeof(PlayAudioEventBase), nameof(PlayAudioEventBase.OnEnter)),
            postfix: new HarmonyMethod(typeof(TollFollow), nameof(TollFollow.AudioPostfix)));
        harmony.Patch(AccessTools.Method(typeof(FsmState), nameof(FsmState.OnEnter)),
            prefix: new HarmonyMethod(typeof(GreetingFollow), nameof(GreetingFollow.EnterPrefix)));
        harmony.Patch(AccessTools.Method(typeof(FsmState), nameof(FsmState.OnEnter)),
            prefix: new HarmonyMethod(typeof(StateEcho), nameof(StateEcho.EnterPrefix)),
            postfix: new HarmonyMethod(typeof(StateEcho), nameof(StateEcho.EnterPostfix)));
        harmony.Patch(AccessTools.Method(typeof(FsmState), nameof(FsmState.OnEnter)),
            prefix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.EnterPrefix)));
        foreach (var onEnter in FightFollow.Watched()) {
            harmony.Patch(onEnter, prefix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.ActionPrefix)));
        }
        harmony.Patch(AccessTools.Method(typeof(ObjectPool), nameof(ObjectPool.Spawn),
                [typeof(UnityEngine.GameObject), typeof(UnityEngine.Transform), typeof(UnityEngine.Vector3), typeof(UnityEngine.Quaternion), typeof(bool)]),
            postfix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.SpawnPostfix)));
        harmony.Patch(AccessTools.Method(typeof(ObjectPool), nameof(ObjectPool.Spawn),
                [typeof(UnityEngine.GameObject), typeof(UnityEngine.Transform), typeof(UnityEngine.Vector3), typeof(UnityEngine.Quaternion), typeof(bool)]),
            postfix: new HarmonyMethod(typeof(StrayConches), nameof(StrayConches.SpawnPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.AudioPlayRandomVoiceFromTableV2), "OnEnter"),
            prefix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.VoicePrefix)),
            postfix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.VoicePostfix)));
        harmony.Patch(AccessTools.Method(typeof(NPCSpeakingAudio), "PlayVoice",
                [typeof(RandomAudioClipTable), typeof(UnityEngine.Vector3), typeof(UnityEngine.AudioSource), typeof(NPCSpeakingAudio)]),
            postfix: new HarmonyMethod(typeof(GreetingFollow), nameof(GreetingFollow.VoicePostfix)));
        VoiceClip.Apply(harmony);
        DialogueHooks.Apply(harmony);
        Achievements.Apply(harmony);
        HeroSplashes.Apply(harmony);
        HiddenAreas.Apply(harmony);
        OwnSeen.Apply(harmony);
        GhostSights.Apply(harmony);
        QuietClean.Apply(harmony);
        WraithGrabs.Apply(harmony);
        DialogueOverlay.Make();
        // SSMP's two copy dispatchers: a mark's record has the last 10 s of copied actions
        var ssmp = typeof(ClientAddon).Assembly;
        var dispatchers = ssmp.GetType("SSMP.Game.Client.Entity.Action.EntityFsmActions", true);
        var data = ssmp.GetType("SSMP.Networking.Packet.Data.EntityNetworkData", true);
        harmony.Patch(AccessTools.Method(dispatchers, "GetNetworkDataFromAction", [data, typeof(FsmStateAction)]),
            postfix: new HarmonyMethod(typeof(Marks), nameof(Marks.SentPostfix)));
        harmony.Patch(AccessTools.Method(dispatchers, "ApplyNetworkDataFromAction", [data, typeof(FsmStateAction)]),
            prefix: new HarmonyMethod(typeof(Marks), nameof(Marks.AppliedPrefix)));
        // (0.7 sounds B) a HostOnly state's copied sends are the scene host's alone: the golem's Break Floor
        harmony.Patch(AccessTools.Method(dispatchers, "ApplyNetworkDataFromAction", [data, typeof(FsmStateAction)]),
            prefix: new HarmonyMethod(typeof(StateEcho), nameof(StateEcho.AppliedPrefix)));
        harmony.Patch(AccessTools.Method(ssmp.GetType("SSMP.Game.Client.GamePatcher", true), "NpcRangeSeesLocalHeroOnly"),
            postfix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.RangePostfix)));

        harmony.Patch(AccessTools.Method(typeof(GameManager), "GetRespawnInfo"),
            prefix: new HarmonyMethod(typeof(GalleonBench), nameof(GalleonBench.Respawn)));

        Logger.LogInfo($"BossRule loaded, {bosses.Count} bosses and {cutscenes.Count} cutscenes in the catalogs");
    }

    private void Update() {
        MultiHits.Frames.Add(UnityEngine.Time.unscaledTime, UnityEngine.Time.unscaledDeltaTime); // (coop, 0.3.23) a catch's freeze
        _client?.Tick();
        if (_client?.Connected == true) CaravanRespawn.Tick();
        GalleonBench.Tick();
        Marks.Tick(_client?.Connected == true);
        QuestRewards.Tick();
        GreetingFollow.Tick();
        StateEcho.Tick();
        FightFollow.Tick();
    }

    private void LateUpdate() {
        if (_client?.Connected == true) ClockFollow.LateTick();
        if (_client?.Connected == true) SeaFollow.LateTick();
    }
}
