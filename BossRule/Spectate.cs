using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using GlobalEnums;
using HarmonyLib;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// Watching a listed boss fight after going down, in each player's game: instead of dying, the player watches a
/// friend until the fight is won (back next to a friend, full health, rosaries kept, no cocoon) or everyone is down
/// (the game's own death after all). The server decides which, from every fighter's down (the last one's too).
/// (0.7.2) Outside a listed fight a player goes down the same way while a friend stands in the room, for ReviveRule.WaitS
/// at most. In both the hero lies where it fell, and a friend beside it can get it up (ReviveHelp).
/// </summary>
internal sealed class Spectate {
    public static Spectate? Instance { get; private set; }

    /// <summary>
    /// Whether the local player is down: watches a boss fight, or (0.7.2) waits for a friend.
    /// </summary>
    public static bool Watching => Instance?._watching ?? false;

    /// <summary>
    /// (coop) Whether a boss fight is on in this room (a friend's talk then goes to the chat, not over the fight), this
    /// player in it or not (0.7.3).
    /// </summary>
    public static bool FightOnIn(string scene) => Instance?._fight.On(scene) ?? false;

    /// <summary>
    /// (0.7.2) Whether that other player in this room is down, as the server told this game: the one place the shared
    /// scenes and waits ask. For this game's own player: <see cref="Watching"/>. On the server: FightRooms.IsDown.
    /// </summary>
    public static bool IsDown(ushort id) => Instance?._down.Contains(id) ?? false;

    /// <summary>(0.7.4) Whether this player is down and can still get up: not one dying for good.</summary>
    private bool Down => _watching && _diesAt < 0f;

    private static bool _bypass;

    /// <summary>
    /// Whether this game is on its way to the main menu: the player's Quit to Menu, or SSMP after a lost connection.
    /// Set by a prefix on both games' ReturnToMainMenu, cleared on the next connect. A quit the game refuses sets nothing.
    /// </summary>
    public static bool Leaving;

    private readonly IClientManager _client;
    private readonly IReadOnlyList<BossEntry> _bosses;
    private readonly Action<string, bool, bool> _sendDowned;
    private readonly Action<string> _sendDefeated;
    private readonly Action<string> _sendGaveUp;
    private readonly ReviveHelp _help;
    private readonly HoldTimer _givesUp = new(ReviveRule.GiveUpS);
    private readonly OwnFight _fight = new();
    private List<string> _flags = new();
    private HashSet<string> _beaten = new();
    private HashSet<string> _arenaWon = new();
    private HashSet<string> _arenaOpen = new();
    private readonly Dictionary<string, float> _flagSince = new();
    private float _nextArenaLook;
    private readonly HashSet<ushort> _down = new();
    private readonly DeathCount _deaths = new();
    private bool _watching;
    private bool _leftWhileWatching;
    private Vector3 _deathPosition;
    private string _room = "";     // where the local player lies
    private Vector3 _liesAt;
    private bool _lies;
    private bool _heldAtDown;      // an enemy held them as the last mask went: its own hold ends on the next frame
    private float _waited;
    private bool _toldGaveUp;
    private float _risenAt = -1f;  // the end of the getting up, below 0 when none runs
    private float _diesAt = -1f;   // (0.7.4) dying for good: when the server is told, below 0 when not
    private bool _toldDeath;
    private int _wordsThen;       // the server's words of the dead that had come by then

    public Spectate(IClientManager client, IReadOnlyList<BossEntry> bosses, Action<string, bool, bool> sendDowned,
        Action<string> sendDefeated, Action<string> sendGaveUp, Action<string, ushort> sendRevive) {
        _client = client;
        _bosses = bosses;
        _sendDowned = sendDowned;
        _sendDefeated = sendDefeated;
        _sendGaveUp = sendGaveUp;
        _help = new ReviveHelp(sendRevive);
        Instance = this;
    }

    public void OnFightStarted(FightStarted packet) {
        _fight.Start(packet.Scene, packet.Self, packet.Fighters, packet.Word);
        // Any of the room's boss flags turning true is the win, should the scene host have held another entry's start
        _flags = _bosses.Where(e => e.Scene == packet.Scene).Select(e => e.Flag).Append(packet.Flag).Distinct().ToList();
        _beaten = new HashSet<string>(_flags.Where(Beaten));
        _arenaWon = new HashSet<string>();  // a won arena's flags are this fight's only
        _arenaOpen = new HashSet<string>();
        _flagSince.Clear();
        _nextArenaLook = 0f;
        _deaths.Reset();
        Debug.Log($"[BossRule] The fight in {packet.Scene} is on: {_fight.Fighters.Count} fighting");
    }

    public void OnOutcome(Outcome packet) {
        var kind = (OutcomeKind) packet.Kind;
        _fight.Self = packet.Self;
        switch (kind) {
            case OutcomeKind.Down:
                _down.UnionWith(packet.Players);
                // Back up already (the fight was won as the word of this down was on its way): the server hears it
                if (packet.Players.Contains(_fight.Self) && !_watching) _sendGaveUp(packet.Scene);
                return;
            case OutcomeKind.Revived:
                _down.Remove(packet.Players[0]);
                if (packet.Players[0] == _fight.Self && Down) GetUp();
                if (packet.Players[1] == _fight.Self) _help.Pay();
                return;
            case OutcomeKind.Died:
                _down.ExceptWith(packet.Players);
                if (packet.Players.Contains(_fight.Self) && Down) DieAfterAll();
                return;
            case OutcomeKind.On:
            case OutcomeKind.Off:
                _fight.Told(packet.Scene, kind == OutcomeKind.On, packet.Word);
                Debug.Log($"[BossRule] The fight in {packet.Scene} is {(_fight.On(packet.Scene) ? "on" : "off")}, says the server ({packet.Word})");
                return;
        }

        if (kind == OutcomeKind.Watch) _down.UnionWith(packet.Players);
        else _down.ExceptWith(packet.Players);
        if (packet.Scene != _fight.Scene && kind != OutcomeKind.Watch) _fight.Told(packet.Scene, false, packet.Word);  // (0.7.3)
        // (0.7.2) one who came in after the start and went down here gets the fight's end too, which names them
        if (packet.Scene != _fight.Scene && !(_watching && packet.Players.Contains(_fight.Self))) return;

        // (0.7 hits, C14) the room's game adds the other fighters' downs to the room's death count, if it keeps one
        // shortcut: a scene host that changes mid-fight counts from then on; fine while the room's game stays
        if (DeathCount.Rooms.TryGetValue(packet.Scene, out var counter) && _client.IsSceneHost &&
            _deaths.Adds(kind, packet.Players, _fight.Self) is var added and > 0) {
            PlayerData.instance.SetInt(counter, PlayerData.instance.GetInt(counter) + added);
            Debug.Log($"[BossRule] {counter} +{added} for the other fighters' downs in {packet.Scene}");
        }

        if (kind == OutcomeKind.Watch) return;

        // Won or wiped: the fight is over, for a watcher the outcome does not name too (its down came too late)
        if (_watching && !Down) Debug.Log($"[BossRule] {kind} came while dying: dead for good all the same");
        var action = OutcomeRule.ForLocal(Down, kind);
        _fight.Told(packet.Scene, false, packet.Word);
        _fight.End();
        if (action == ReturnAction.ComeBack) ComeBack();
        else if (action == ReturnAction.DieAfterAll) DieAfterAll();
    }

    /// <summary>
    /// The connection ended: a watcher, now alone, dies the normal way, unless the game is leaving for the main menu.
    /// SSMP ends the connection as a quit starts, before the game's own menu call, so this is decided on the next
    /// frame; a death started now would turn pause off, and the game would cancel the quit.
    /// </summary>
    public void OnDisconnect() {
        var watching = _watching;
        _fight.Forget();
        _down.Clear();
        if (watching) _leftWhileWatching = true;
    }

    /// <summary>(0.7.2) Another player left the room or the game: down here no more.</summary>
    public void OnLeft(ushort id) => _down.Remove(id);

    /// <summary>(0.7.2) This game changes room: the server tells who lies in the next one.</summary>
    public void OnRoom(string room) {
        _down.Clear();
        _fight.EnterRoom(room);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]  // so revive_saves' twin can skip it
    public static void LeavingPrefix() => Leaving = true;

    /// <summary>The pause menu's quit, which the game may refuse (ReviveRule.QuitGoes).</summary>
    public static void QuitPrefix() {
        if (GameManager.instance.playerData is not { } pd || ReviveRule.QuitGoes(pd.disablePause, pd.disableSaveQuit)) LeavingPrefix();
    }

    /// <summary>
    /// Once per frame: report the boss beaten when its flag turns true in this game (the server keeps the first
    /// report), and keep the camera on a friend who still fights.
    /// </summary>
    public void Tick() {
        if (_leftWhileWatching) {
            _leftWhileWatching = false;
            // (0.7.4) a connection lost before the server heard of a death for good: no death
            if (Leaving || HeroController.SilentInstance == null || !Down) {
                StopWatching();
            } else if (_risenAt >= 0f) {
                Risen(HeroController.instance);  // a friend had them up already
            } else {
                DieAfterAll();
            }
        }

        if (_watching) TickDown();
        else if (!Ghosts.Here && !SteelDeath()) _help.Tick(DownedBeside(), GameManager.SilentInstance?.sceneName ?? "");
        GhostHero.Sign();
        ReviveSign.Tick();
        if (_fight.Scene == null) return;

        LookAtArenas();
        foreach (var flag in _flags.Where(f => !_beaten.Contains(f) && (_arenaWon.Contains(f) || FlagWon(f))).ToList()) {
            _beaten.Add(flag);
            _sendDefeated(_fight.Scene);
        }
    }

    /// <summary>
    /// (0.7.2) A frame of the local player's time down: the fall to the ground, the camera on a friend, the wait outside a
    /// listed fight and giving it up, or the end of getting up.
    /// </summary>
    private void TickDown() {
        var hero = HeroController.SilentInstance;
        if (hero == null || GameManager.SilentInstance == null) return;
        if (_diesAt >= 0f) {
            TickDying(hero);
            return;
        }

        if (GameManager.instance.sceneName != _room) {
            // the story took this game to another room: up there, no death
            hero.AddHealth(ReviveRule.Masks);
            Risen(hero);
            return;
        }

        if (_risenAt >= 0f) {
            if (Time.time >= _risenAt) Risen(hero);
            return;
        }

        if (_heldAtDown) {
            _heldAtDown = false;
            LetTheHolderGo(hero);
        }

        if (!hero.controlReqlinquished) hero.RelinquishControl();
        var at = _liesAt;
        at.y = Mathf.MoveTowards(hero.transform.position.y, _liesAt.y, FallSpeed * Time.deltaTime);
        hero.transform.position = at;
        if (at.y <= _liesAt.y) _lies = true;
        // each frame: a boss's roar, over, gives the hero its own clips back. SSMP sends FallToProstrate, which ends in the
        // lying pose; it does not send "Prostrate"
        var clip = _lies ? "FallToProstrate" : "Fall";
        if (hero.AnimCtrl.animator.CurrentClip?.name != clip) {
            hero.StopAnimationControl();
            hero.AnimCtrl.PlayClipForced(clip);
        }

        SpectateCamera.Follow(FriendStanding() ?? hero.transform);
        if (InFight()) {
            ReviveSign.Show(null, "Down: a friend can revive you");
            return;
        }

        _waited += Time.deltaTime;
        var givesUp = _givesUp.Step(GameManager.instance.inputHandler.inputActions.Cast.IsPressed, Time.deltaTime);
        if ((givesUp || _waited >= ReviveRule.WaitS) && !_toldGaveUp) {
            _toldGaveUp = true;  // the server has the word: a revive that came first stands
            _sendGaveUp(_room);
        }

        ReviveSign.Show(null, $"Down: {Mathf.CeilToInt(Mathf.Max(0f, ReviveRule.WaitS - _waited))}. Hold Bind to give up");
    }

    private const float FallSpeed = 20f;

    /// <summary>
    /// (0.7.1 looks) The flags whose fight's own arena has ended in this room (BossCatalog.WonByArena), looked at every
    /// ARENA_LOOK_S while one is not yet beaten: the room's wave arenas, active ones only, looked for in the rooms alone
    /// (RoomScan: this look runs all through a fight).
    /// </summary>
    private void LookAtArenas() {
        if (!EndsWithArena() || _flags.All(_beaten.Contains) || Time.unscaledTime < _nextArenaLook) return;
        _nextArenaLook = Time.unscaledTime + ArenaLookS;
        // (0.7.2) the room is not loaded here: every player can leave the boss unbeaten, and no outcome ends the look then
        if (_fight.Scene == null || !UnityEngine.SceneManagement.SceneManager.GetSceneByName(_fight.Scene).isLoaded) {
            _arenaWon.Clear();
            _arenaOpen.Clear();
            return;
        }

        var saving = RoomScan.All<BattleScene>()
            .Where(b => b.gameObject.scene.name == _fight.Scene || b.gameObject.scene.name.StartsWith(_fight.Scene + "_"))
            .Where(b => _flags.Contains(b.setPDBoolOnEnd)).ToList();
        _arenaWon = new HashSet<string>(saving.Where(b => BossCatalog.WonByArena(b.setPDBoolOnEnd, b.setPDBoolOnEnd,
            StartGate.BattleCompleted(b))).Select(b => b.setPDBoolOnEnd));
        _arenaOpen = new HashSet<string>(saving.Select(b => b.setPDBoolOnEnd).Where(f => !_arenaWon.Contains(f)));
    }

    /// <summary>
    /// A flag read beaten counts as the win, but while the room's arena that also saves it has not ended (the Swamp
    /// Shaman's, saved as she dies): BossCatalog.WinWaitsForArena, from the first read of it beaten.
    /// </summary>
    private bool FlagWon(string flag) {
        if (!Beaten(flag)) return false;
        if (!WaitsForArenaEnd()) return true;
        if (!_flagSince.TryGetValue(flag, out var since)) _flagSince[flag] = since = Time.unscaledTime;
        return !BossCatalog.WinWaitsForArena(_arenaOpen.Contains(flag), Time.unscaledTime - since);
    }

    /// <summary>
    /// Whether a saved boss flag waits for the arena that saves it too. Not inlined: a twin switches it off, and the
    /// friend's gates in the Swamp Shaman's room open 6.7 s before the host's again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool WaitsForArenaEnd() => true;

    private const float ArenaLookS = 0.2f;

    /// <summary>
    /// Whether a fight whose arena saves its boss's flag is reported won at that arena's end. Not inlined: a twin
    /// switches it off with a patch, and the friend's gates in the Crow Court open 13 s after the host's again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool EndsWithArena() => true;

    // (0.5.1) a row whose win sets no PlayerData bool by its "beaten" test, its BattleScene's end too (BeatenTest.Ended)
    private bool Beaten(string flag) => PlayerData.instance != null &&
        (_bosses.FirstOrDefault(e => e.Scene == _fight.Scene && e.Flag == flag) is { } entry
            ? BossCatalog.Won(entry, PlayerData.instance.GetBool, BeatenTest.Ended)
            : PlayerData.instance.GetBool(flag));

    /// <summary>
    /// Prefix on <c>HeroController.Die(bool nonLethal, DeathTypes deathType)</c>: a fighter who goes down while a friend
    /// still fights watches instead.
    /// </summary>
    public static bool DiePrefix(HeroController __instance, bool nonLethal, ref IEnumerator __result) {
        if (_bypass) {
            _bypass = false;
            return true;
        }

        // While watching, the game can call its death again (damage ticks such as acid or frost): nothing happens
        if (Instance?._watching == true || Ghosts.Here) {
            __result = Nothing();
            return false;
        }

        var s = Instance;
        if (s == null || nonLethal || GameManager.instance == null) return true;
        var steel = SteelDeath();
        if (s._client.Players.Count == 0) return !steel || !s.DieForGood(__instance, ref __result);

        var fights = s.InFight();
        if (!fights && !steel && !ReviveRule.GoesDown()) return true;

        // (0.7.4) nobody is revived in a Steel Soul save (the decision "2026-12-29 In Steel Soul with friends nobody is revived")
        var friendUp = !steel && (fights
            ? s._fight.Fighters.Any(id => id != s._fight.Self && !s._down.Contains(id) && !Ghosts.Is(id) && s._client.TryGetPlayer(id, out _))
            : s.FriendStanding() != null);
        // The server needs every down, the last one's too, to tell when nobody is left standing
        s._sendDowned(GameManager.instance.sceneName, friendUp, steel);
        if (!friendUp) return !steel || !s.DieForGood(__instance, ref __result);

        s.StartWatching(__instance);
        __result = Nothing();
        return false;
    }

    private static IEnumerator Nothing() {
        yield break;
    }

    /// <summary>
    /// (0.7.4, Steel Soul with friends) Whether a death here is one for good: this save's mode is on, and it is no death in a
    /// memory, which the game makes a harmless one too.
    /// </summary>
    private static bool SteelDeath() => GhostHero.ForGood() &&
        PlayerData.instance is { permadeathMode: PermadeathModes.On } && !GameManager.instance.IsMemoryScene();

    /// <summary>
    /// (0.7.4) A death in a Steel Soul save: not the game's own, which would end the run, but one for good. The
    /// hero lies until the server's word (GhostHero), half a second on: what they carried is gone, as in the game's own
    /// death, and that is on its way first. False, and the game's own death runs, in a save nobody else has played.
    /// </summary>
    private bool DieForGood(HeroController hero, ref IEnumerator result) {
        if (LastDeath.GamesOwn(GhostHero.Online, Ghosts.PlayedAlone, _client.Players.Count, !GhostHero.Online && GhostHero.OthersPlayed())) return false;
        StartWatching(hero);
        DeliveryQuestItem.BreakAll();
        _diesAt = Time.unscaledTime + 0.5f;
        _toldDeath = false;
        Debug.Log("[BossRule] A death in a Steel Soul save: dead for good");
        result = Nothing();
        return true;
    }

    private void TickDying(HeroController hero) {
        if (!hero.controlReqlinquished) hero.RelinquishControl();
        SpectateCamera.Follow(FriendStanding() ?? hero.transform);
        if (_toldDeath || Time.unscaledTime < _diesAt) return;
        _toldDeath = true;
        _wordsThen = Ghosts.Words;
        GhostHero.TellDeath();
    }

    /// <summary>
    /// (0.7.4) Each frame, for the server's answer: a ghost now, or the game's own death where the save is no Steel Soul one.
    /// </summary>
    public void LookBuried() {
        if (!_watching) return;
        if (Ghosts.Here) Recover(HeroController.instance);
        else if (_diesAt >= 0f && LastDeath.Refused(_toldDeath, _wordsThen, Ghosts.Words, Ghosts.Steel)) EndRun();
    }

    /// <summary>The game's own death, whatever this player is doing.</summary>
    public void EndRun() {
        var hero = HeroController.instance;
        Recover(hero);
        // the last one may have died while this ghost watched in a memory, where the game's own death is a harmless one
        if (PlayerData.instance.permadeathMode == PermadeathModes.On && GameManager.instance.IsMemoryScene() && Ghosts.Over)
            PlayerData.instance.permadeathMode = PermadeathModes.Dead;
        _bypass = true;
        hero.StartCoroutine((IEnumerator) AccessTools.Method(typeof(HeroController), "Die").Invoke(hero, [false, HeroController.DeathTypes.Normal]));
    }

    private void StartWatching(HeroController hero) {
        _watching = true;
        _diesAt = -1f;
        _room = GameManager.instance.sceneName;
        _waited = 0f;
        _toldGaveUp = false;
        _risenAt = -1f;
        _givesUp.Step(false, 0f);
        _deathPosition = hero.transform.position;
        _heldAtDown = EndsHolds() && (EndHold(hero) || AngelGrabEnd.Holding() != null);  // first: the release gives back what is taken here
        hero.SetDamageMode(DamageMode.NO_DAMAGE);
        hero.RelinquishControl();
        hero.AffectedByGravity(false);
        hero.Body.linearVelocity = Vector2.zero;
        hero.Body.bodyType = RigidbodyType2D.Kinematic;
        HeroBox.Inactive = true;
        _client.SetLocalPlayerTargetable(false);
        _liesAt = LiesAt(hero);
        _lies = Mathf.Abs(_liesAt.x - _deathPosition.x) > 0.01f;  // put on its last safe ground, not fallen there
        if (_lies) hero.transform.position = _liesAt;
        SpectateCamera.Follow(FriendStanding() ?? hero.transform);
        Debug.Log($"[BossRule] Down in {_room}, {(InFight() ? "watching the boss fight" : "waiting for a friend")}: lies at {_liesAt}");
    }

    /// <summary>
    /// (0.7.2) Whether an enemy's hold ends as the held player goes down. Swamp Barnacles and Gloomflies kill while they
    /// hold and leave the rest to the death: without it the hero stayed hidden on its own screen after it got up
    /// (NOTES 3363). Not inlined: revive's twin +held switches it off.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool EndsHolds() => true;

    private static bool EndHold(HeroController hero) {
        if (PlayMakerFSM.FindFsmOnGameObject(hero.gameObject, "Roar and Wound States") is not { ActiveStateName: "Hero Grab" } grab) return false;
        grab.SendEvent("HERO GRAB RELEASE FORCED");  // the game's own way out of any grab
        return true;
    }

    /// <summary>What held the hero goes on as after one who got away (BarnacleHold: the game that runs the room holds them).</summary>
    private void LetTheHolderGo(HeroController hero) {
        if (AngelGrabEnd.Holding() is { } angel) {
            // (0.7.3) the Blue Angel kills on a stage above the room: down where she puts a hero who lives
            AngelGrabEnd.Release(angel, hero);
            _deathPosition = hero.transform.position = _liesAt = LiesAt(hero);
            _lies = true;
            Debug.Log($"[BossRule] The Blue Angel let the downed player go: lies at {_liesAt}");
            return;
        }

        foreach (var fsm in RoomScan.All<PlayMakerFSM>().Where(f => f is { enabled: true, FsmName: "Control" })) {
            if (BarnacleHold.Release(fsm.ActiveStateName) is not { } way || fsm.Fsm.GetState(BarnacleHold.Kills) == null) continue;
            Debug.Log($"[BossRule] {fsm.gameObject.name} let the downed player go: {fsm.ActiveStateName} to {way}");
            fsm.SetState(way);
        }
    }

    /// <summary>
    /// (0.7.2) Where the body comes to lie: the ground under it, or the game's own last safe ground when there is none in
    /// reach, or spikes, lava, a pit or water in between, where no friend could stand beside it; (0.7.4) also in steam or a
    /// fan (InTrap). (0.7.3) Over water with
    /// that ground off the screen it floats: a friend swims to it (ReviveRule.Floats).
    /// </summary>
    private const float AboveWater = 0.3f;  // the feet just out of it: in it the game makes the hero swim

    private static Vector3 LiesAt(HeroController hero) {
        var at = hero.transform.position;
        var ground = hero.FindGroundPoint(at, true);
        var safe = PlayerData.instance.hazardRespawnLocation;
        var none = ground.y >= at.y + 1f || ground == (Vector3) (Vector2) at;
        var below = Physics2D.OverlapAreaAll(new Vector2(at.x - 0.4f, at.y + 0.5f), new Vector2(at.x + 0.4f, ground.y - 0.8f));
        var hurts = below.Any(c => c.GetComponent<DamageHero>() is
            { enabled: true, hazardType: not (HazardType.NON_HAZARD or HazardType.ENEMY or HazardType.EXPLOSION) });
        if (!none && !hurts) hurts = InTrap(hero, ground, safe);
        var water = Waters(below);
        Debug.Log($"[BossRule] A body at {at}: ground {ground}, last safe ground {safe}, over water {water.Count}, hurt {hurts}");
        if ((none || hurts || water.Count > 0) && safe != Vector3.zero) {
            if (!none && !hurts && ReviveRule.Floats(safe.x - at.x, safe.y - at.y, TakesSilk(water), IsSalt(water)))
                return new Vector3(at.x, water.Max(w => w.HeroSurfaceY) + AboveWater, at.z);
            ground = hero.FindGroundPoint(safe, true);
            var over = Waters(Physics2D.OverlapAreaAll(new Vector2(safe.x - 0.4f, safe.y + 0.5f), new Vector2(safe.x + 0.4f, ground.y)));
            if (over.Count > 0 && !TakesSilk(over) && ReviveRule.Sinks(ground.y, over.Max(w => w.HeroSurfaceY)))
                ground.y = over.Max(w => w.HeroSurfaceY) + AboveWater;
        }

        return new Vector3(ground.x, ground.y, at.z);
    }

    /// <summary>
    /// (0.7.4) Whether the ground is in steam or a fan and the last safe ground is not (ReviveRule.LeavesTrap). LiesAt's
    /// own look misses them: steam's collider is off between two blows, and a fan has no DamageHero. Both hurt by one FSM,
    /// its Hazard Hit true. Not in a listed boss fight: whether that ground is in its closed arena is not known.
    /// </summary>
    private static bool InTrap(HeroController hero, Vector3 ground, Vector3 safe) {
        if (safe == Vector3.zero || FightOnIn(GameManager.instance.sceneName)) return false;
        var traps = RoomScan.All<PlayMakerFSM>()
            .Where(f => f.enabled && f.FsmVariables.FindFsmBool("Hazard Hit") is { Value: true })
            .Select(f => f.GetComponent<Collider2D>()).Where(c => c != null).Select(Presence.ArenaBounds)
            .Select(b => (b.min.x, b.min.y, b.max.x, b.max.y)).ToList();
        var there = hero.FindGroundPoint(safe, true);
        return ReviveRule.LeavesTrap(ground.x, ground.y, there.x, there.y, traps);
    }

    private static readonly AccessTools.FieldRef<MaggotRegion, SurfaceWaterRegion> MaggotWater =
        AccessTools.FieldRefAccess<MaggotRegion, SurfaceWaterRegion>("surfaceWater");

    private static List<SurfaceWaterRegion> Waters(Collider2D[] found) =>
        found.Select(c => c.GetComponent<SurfaceWaterRegion>()).Where(w => w != null).ToList();

    private static bool TakesSilk(List<SurfaceWaterRegion> water) =>
        RoomScan.All<MaggotRegion>().Any(m => m.IsActive && water.Contains(MaggotWater(m)));

    private static readonly AccessTools.FieldRef<SaltWater, SurfaceWaterRegion> SaltsWater =
        AccessTools.FieldRefAccess<SaltWater, SurfaceWaterRegion>("surfaceWater");

    private static bool IsSalt(List<SurfaceWaterRegion> water) =>
        RoomScan.All<SaltWater>().Any(s => s.IsActive && water.Contains(SaltsWater(s)));

    /// <summary>(0.7.2) A friend got them up: masks at once, control when the clip ends, then a moment nothing hurts.</summary>
    private void GetUp() {
        var hero = HeroController.instance;
        SpectateCamera.Restore();
        hero.transform.position = _liesAt;
        hero.AddHealth(Mathf.Max(0, ReviveRule.Masks - PlayerData.instance.health));
        if (ReviveRule.WashesSalt()) hero.ResetSaltEffect();
        hero.AnimCtrl.PlayClipForced("Prostrate Rise");
        _risenAt = Time.time + Mathf.Clamp(hero.AnimCtrl.GetClipDuration("Prostrate Rise"), 0f, 1.5f);
        Debug.Log($"[BossRule] A friend revived this player: {PlayerData.instance.health} masks");
    }

    private void Risen(HeroController hero) {
        Recover(hero);
        Traverse.Create(hero).Method("StartInvulnerable", ReviveRule.SafeS).GetValue();
    }

    private void ComeBack() {
        var hero = HeroController.instance;
        var friend = FriendStanding() ?? AnyFriend();
        hero.transform.position = friend != null ? friend.position + Vector3.right : _deathPosition;
        Recover(hero);
        hero.RefillHealthToMax();
        Debug.Log("[BossRule] The boss was beaten: back in");
    }

    private void DieAfterAll() {
        var hero = HeroController.SilentInstance;
        if (hero == null) {
            StopWatching();
            return;
        }

        hero.transform.position = _deathPosition;
        Recover(hero);
        _bypass = true;
        hero.StartCoroutine((IEnumerator) AccessTools.Method(typeof(HeroController), "Die").Invoke(hero, [false, HeroController.DeathTypes.Normal]));
        Debug.Log("[BossRule] Everyone is down: a normal death");
    }

    /// <summary>
    /// Leaving the game while watching: no death on the way out, just the hero back to normal (if still there).
    /// </summary>
    private void StopWatching() {
        var hero = HeroController.SilentInstance;
        if (hero != null) {
            Recover(hero);
        } else {
            _watching = false;
            _risenAt = _diesAt = -1f;
            SpectateCamera.Restore();
            HeroBox.Inactive = false;
            _client.SetLocalPlayerTargetable(true);
        }

        Debug.Log("[BossRule] Left the game while watching: no death");
    }

    private void Recover(HeroController hero) {
        _watching = false;
        _diesAt = -1f;
        _risenAt = -1f;
        SpectateCamera.Restore();
        hero.Body.bodyType = RigidbodyType2D.Dynamic;
        hero.AffectedByGravity(true);
        HeroBox.Inactive = false;
        hero.SetDamageMode(DamageMode.FULL_DAMAGE);
        hero.RegainControl();
        hero.StartAnimationControl();
        _client.SetLocalPlayerTargetable(true);
    }

    /// <summary>Whether the local player fights in this room's listed boss fight.</summary>
    private bool InFight() => _fight.In(GameManager.SilentInstance?.sceneName);

    /// <summary>
    /// A friend in this room who still stands: the one to watch, a fighter first.
    /// </summary>
    private Transform? FriendStanding() =>
        _client.Players.Where(p => p.IsInLocalScene && !IsDown(p.Id) && p.PlayerObject != null)
            .OrderByDescending(p => _fight.Fighters.Contains(p.Id)).Select(p => p.PlayerObject!.transform).FirstOrDefault();

    /// <summary>(0.7.2) The downed player this hero stands beside, the nearest of several (0.7.4).</summary>
    private IClientPlayer? DownedBeside() {
        if (_down.Count == 0 || HeroController.SilentInstance is not { } hero) return null;
        var at = hero.transform.position;
        var downed = _client.Players.Where(p => p.IsInLocalScene && IsDown(p.Id) && !GhostSights.Unseen(p.Id) && p.PlayerObject != null).ToList();
        var pick = ReviveRule.Nearest(downed.Select(p => (p.Id, p.PlayerObject!.transform.position.x - at.x,
            p.PlayerObject.transform.position.y - at.y)), _help.Helped);
        return downed.FirstOrDefault(p => p.Id == pick);
    }

    private Transform? AnyFriend() =>
        _client.Players.Where(p => p.PlayerObject != null).Select(p => p.PlayerObject!.transform).FirstOrDefault();
}
