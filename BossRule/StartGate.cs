using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// Holds a listed boss fight's start in every player's game until every connected player is in the arena: each game
/// runs its own arena (its gates and start ranges are no SSMP entities), so a start held only where the boss runs would
/// let another game's arena start and close its gates in front of a player still on the way. Two Harmony prefixes do
/// the holding: on <c>Fsm.ProcessEvent</c>, which every PlayMaker event an FSM receives goes through, and on
/// <c>BattleScene.StartBattle</c> for wave arenas. With the host's wait rule off it holds nothing. The scene host's game
/// (whose game runs the boss) shows the waiting line, and at the start sets the boss's health and tells the server.
/// </summary>
internal sealed class StartGate {
    /// <summary>
    /// The armed gate, for the prefixes. One room at a time.
    /// </summary>
    public static StartGate? Armed { get; private set; }

    /// <summary>
    /// (coop) Which other players' games have this room's boss (BossReady); the game that runs it holds the start for them.
    /// </summary>
    public static readonly ReadyWait Loaded = new();

    /// <summary>
    /// (coop) From a room's start (or the join) until a gate is armed: the gate to arm and the room's catalog entries.
    /// The look for a start's FSM runs every 0.5 s (BossRuleClientAddon.TryArm); a start that comes first arms the gate
    /// on the spot (<see cref="ArmOnStart"/>).
    /// </summary>
    public static (StartGate Gate, IReadOnlyList<BossEntry> Entries)? Unarmed { get; set; }

    /// <summary>
    /// (coop) A disconnect forgets the room's entries: they stayed, so a start event in the moments before the menu armed
    /// a gate whose wait rule needs the connection. Not inlined: disconnect_start's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void ForgetRoom() => Unarmed = null;

    private readonly IClientManager _client;
    private readonly Action<string, string> _sendStatus;
    private readonly Action<BossEntry, ushort[], bool> _fightStarted;
    private BossEntry? _entry;
    private PlayMakerFSM? _fsm;
    private BattleScene? _battle;
    private bool _refights;
    private List<Collider2D> _area = new();
    private string? _pendingEvent;
    private bool _pendingBattle;
    private string _scene = "";
    private string _message = "";
    private BossEntry? _began; // the entry whose hold ended here: its fight is on (InFight)
    private BattleScene? _followedBattle;
    private string _followedScene = "";
    private bool _shutOnward;
    private readonly List<(GameObject Parent, List<GameObject> Kept)> _madeOn = [];
    private bool _loadHeld;
    private bool _loadTold; // (0.7.1 hits, K10) the room was told this fight waits for a game's load
    private bool _goTold; // (0.7.2) the log says once that this fight goes without a game's boss: Tick asks every frame
    private bool _followed;
    private bool _off; // (0.7.4) the start held here is for a boss that is off in this game (KeepsOff)
    private float? _offTold; // when the running game was last told of it
    private bool _followsOnceIn; // (0.7.2) the scene host's fight is on; this game's hero is still outside its box

    /// <summary>A follow message's state: this game's held start went, in a game that is not the scene host.</summary>
    public const string StartedPrefix = FollowedStart.Prefix;

    /// <summary>(coop, 0.5 enemies B) Sends that a scene's fight (by its boss's flag) started in this game: to the scene
    /// host, whose own start then runs (<see cref="FollowOtherStart"/>).</summary>
    public static Action<string, string>? TellSceneHost;

    /// <param name="client">SSMP's client manager.</param>
    /// <param name="sendStatus">Sends the waiting line for a scene to the server ("" once nobody is missing).</param>
    /// <param name="fightStarted">Called when a fight starts: the entry, the other players in the arena, and whether
    /// the local player is in it.</param>
    public StartGate(IClientManager client, Action<string, string> sendStatus, Action<BossEntry, ushort[], bool> fightStarted) {
        _client = client;
        _sendStatus = sendStatus;
        _fightStarted = fightStarted;
    }

    public BossEntry? Entry => _entry;

    /// <summary>
    /// (0.7.3) The start this gate holds is the one on SSMP's copy once the original is off (WaitRule.HoldsCopys). The
    /// kelp hulk carries his own pickup: the other game's start went to the original's, which is off, so the copy's kept
    /// its white glint through the whole fight and could still be pressed.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private void HoldLive() {
        if (_fsm == null || _entry == null || FindFsm(_entry.Start) is not { } live || live == _fsm ||
            !WaitRule.HoldsCopys(_fsm.gameObject.activeInHierarchy, live.gameObject.activeInHierarchy, live.gameObject.name)) return;
        _fsm = live;
        Debug.Log($"[BossRule] The start of {_entry.Boss} is held on {live.transform.root.name}'s {live.gameObject.name} now");
    }

    /// <summary>
    /// Hold this entry's fight start: its FSM events (fsm entries) or its battle (battleScene entries).
    /// </summary>
    public void Arm(BossEntry entry, PlayMakerFSM? fsm, BattleScene? battle) {
        Disarm();
        _entry = entry;
        _fsm = fsm;
        _battle = battle;
        _refights = HoldsRefights();
        _area = Presence.AreaColliders(entry);
        _scene = entry.Scene;
        _shutOnward = false;
        _loadHeld = false;
        _loadTold = false;
        _goTold = false;
        _followed = false;
        _off = false;
        Loaded.Restart();
        Armed = this;
        Unarmed = null;
        Debug.Log($"[BossRule] Holding the start of {entry.Boss} ({entry.Flag}) until everyone is in the arena");
    }

    /// <summary>
    /// The fight is on in the scene host's game (the server says so): an arena still waiting here starts too, since its
    /// own start can happen in one game only (a trap bench broken in the host's game, a boss's own FSM starting its
    /// battle). This game holds it as any start until everyone is in.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public void FollowStart(string scene, string flag) {
        if (_entry == null || _entry.Scene != scene || _entry.Flag != flag) return;
        if (LocalOutside()) {
            // (0.7.2) a box is no trigger that starts this arena as the hero walks in: Tick follows then
            _followsOnceIn = _entry.Area.Kind == "box";
            return;
        }

        _followsOnceIn = false;
        _followed = true;
        ShutSpot(_entry);
        if (_battle != null) {
            _followedBattle = _battle;
            _followedScene = scene;
            _battle.StartBattle();
        } else {
            HoldLive();
            if (_fsm != null && _entry.WaitingIn(_fsm.ActiveStateName, _refights)?.FirstEvent is { } start) {
                LeaveOutPose(_fsm);
                Send(_fsm, start, Then(start));
            }

            // (0.4 world, 3b A) a wave arena its boss's own FSM starts (Bone_East_25's resting guard wakes, then its
            // Battle Scene): here the boss is SSMP's copy, whose FSM never wakes, so the arena never started in this
            // game (arena25-p3: "started: the host's at 0.6 s, the friend's never") and the win had none to end
            if ((ArenaStart.FollowerStartsArena(scene) || !WaitsForStartFsm()) && BossArena(scene) is { } arena &&
                !BattleStarted(arena) && !BattleCompleted(arena)) {
                _followedBattle = arena;
                _followedScene = scene;
                arena.StartBattle();
            }
        }

        Debug.Log($"[BossRule] The fight with {_entry?.Boss ?? flag} is on in the scene host's game: this arena follows");
    }

    /// <summary>
    /// (coop, 0.5 enemies B) The fight's held start went in another player's game, which is not the scene host (Grand
    /// Mother Silk's challenge pressed there): this game, the scene host, starts it too. Its own start FSM is sent its
    /// start event if it waits for it (the hold lets it through, as everyone is in: the boss starts here, where it
    /// runs); else the fight is started all the same, so the boss is scaled and the server hears of it. (0.5.1) A wave
    /// arena's start, held here or still waiting, goes too, as in <see cref="FollowStart"/>: Started() disarms, which
    /// dropped a held one, and the boss never started where it runs (Moss Mother, World B's walk_past after snare_ending).
    /// (0.7.1 looks) An FSM's held start too (FollowedStart.StillHeld).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public void FollowOtherStart(string scene, string flag, ushort? starter = null) {
        if (_entry == null || _entry.Scene != scene || _entry.Flag != flag) return;
        Debug.Log($"[BossRule] The fight with {_entry.Boss} ({flag}) started in another player's game: it starts here" +
                  (starter is { } by ? $" (started by {by})" : ""));
        HoldLive();
        if (_fsm != null) LeaveOutPose(_fsm);
        if (_fsm != null && _entry.WaitingIn(_fsm.ActiveStateName, _refights)?.FirstEvent is { } start) {
            Send(_fsm, start, Then(start));
        }

        var (battle, fsm, held) = (_battle, _fsm, FollowedStart.StillHeld(_pendingEvent));
        var then = held == null ? null : Then(held);
        // (coop, 0.6 test PC) the starter is a fighter, though its hero may not be in the arena here yet (FollowedStart)
        if (_entry != null) Started(starter);
        if (battle != null && !BattleStarted(battle) && !BattleCompleted(battle)) battle.StartBattle();  // disarmed: it goes
        if (held != null && fsm != null) {
            Debug.Log($"[BossRule] Letting {held} go to {fsm.FsmName} in {fsm.ActiveStateName}");
            Send(fsm, held, then);
        }
    }

    /// <summary>
    /// (coop) This game's hero takes input again while this game holds the start of a boss whose start leaves the hero
    /// held (bosses.json's release) for the players not in yet: the Widow's talk ends without giving the hero back and only
    /// her roar does, which waits with her start, so the talker stood held until the last player came in. (A game that
    /// does not run her gives its hero back at her talk's end: CutsceneFollower.Release.) Not while the hero changes room,
    /// respawns or is dead.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Release(string why) {
        if (HeroController.SilentInstance is not { acceptingInput: false } hero ||
            hero.cState.transitioning || hero.cState.hazardRespawning || hero.cState.dead) return;
        hero.RegainControl();
        Debug.Log($"[BossRule] The hero takes input again: {why}");
    }

    /// <summary>
    /// This game's player is outside the arena (the wait rule off lets a fight start without it): its arena stays
    /// open, so its gates do not shut it out.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public bool LocalOutside() =>
        _entry != null && !Presence.Collect(_entry, _client, _area).Any(p => p.Id == Presence.LocalId && p.InArea);

    /// <summary>
    /// (0.7.1 looks) Whether this game's player is in the fight of the boss that arena holds: inside it
    /// (ArenaWave.InsideArena), and past this game's hold of the fight's start, or in the fight's area while the hold
    /// still waits for a start that never comes here (Bone_East_25's guard is SSMP's copy and never wakes). Not for an
    /// arena that is itself the fight's start: its hero's walk-in starts it.
    /// </summary>
    public bool InFight(BattleScene battle) {
        var entry = _entry ?? _began;
        if (entry == null || entry.Start.Kind == "battleScene" || !HoldsBoss(battle, entry) || LocalOutside()) return false;
        var box = battle.GetComponents<Collider2D>();
        return ArenaWave.InsideArena(entry.Area.Kind == "room", box.Length > 0, ArenaGates.HeroInside(box));
    }

    /// <summary>
    /// The fight was won: a wave arena this game started only because the scene host's had (FollowStart) ends here too,
    /// and so does any other wave arena of the room still fighting here (Bone_East_25's starts from its boss's own FSM).
    /// Their waves count SSMP's hidden originals of the enemies, which never leave, so they never ended by themselves
    /// and kept the friend shut in after the fight.
    /// (0.7.3) savedBy: BossCatalog.EndsWhenSaved's flag. The battle then stays on until EndWaiting ends it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public void EndFollowed(string scene, string? savedBy) {
        var followed = _followedScene == scene ? _followedBattle : null;
        _followedBattle = null;
        _followsOnceIn = false;
        ArenaWaves.Won(scene);
        if (_client.IsSceneHost) return;  // its arenas end by their own count; a sweep could cut a later wave short

        var battles = UnityEngine.Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)
            .Where(b => b == followed || InRoom(b, scene)).ToList();
        var ended = battles.Where(b => (b == followed || BattleStarted(b) || ArenaWaves.Started(b)) && !BattleCompleted(b)).ToList();
        if (savedBy != null && WaitsForFarewell()) {
            _waiting = (ended, savedBy);
            Debug.Log($"[BossRule] The fight in {scene} was won: {ended.Count} wave arenas here wait for {savedBy}");
            return;
        }

        foreach (var battle in ended) battle.DoEndBattle();
        foreach (var battle in battles.Except(ended).Where(b => b.isActiveAndEnabled && b.openGatesOnEnd)) {
            battle.StartCoroutine(OpenWhenCompleted(battle));
        }

        Debug.Log($"[BossRule] The fight in {scene} was won: {ended.Count} wave arenas here end with the scene host's");
    }

    private static (List<BattleScene> Battles, string Flag)? _waiting;

    /// <summary>
    /// (0.7.3) Once per frame, before ArenaWaves takes a room over: the battles EndFollowed left on end once their boss's
    /// farewell is saved, or at once when this game runs the room or is alone (ArenaEnd.WaitsForSave). One the farewell
    /// ended here itself, or whose room is gone, is left alone.
    /// </summary>
    public static void EndWaiting() {
        if (_waiting is not var (battles, flag)) return;
        battles.RemoveAll(b => b == null || BattleCompleted(b));
        var saved = PlayerData.instance?.GetBool(flag) == true;
        if (battles.Count > 0 && ArenaEnd.WaitsForSave(saved, ArenaWins.NotSceneHost?.Invoke() == true)) return;
        _waiting = null;
        foreach (var battle in battles) battle.DoEndBattle();
        Debug.Log($"[BossRule] {battles.Count} wave arenas that waited for {flag} end here now (saved: {saved})");
    }

    /// <summary>probe_captain+kneels' switch: off, the town's battle ends in the other player's game as the captain kneels.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsForFarewell() => true;

    /// <summary>
    /// A wave arena the shared save completes here (the scene host's end, synced) sends only the BG QUICK OPEN of a room
    /// loaded after its battle, which some gates do not take (Bone_East_25's ant gate waits for BG OPEN): once it is
    /// completed (the save can come after the win), its gates get the BG OPEN the scene host's had. Open gates ignore it.
    /// </summary>
    private static IEnumerator OpenWhenCompleted(BattleScene battle) {
        for (var waited = 0f; waited < 15f && !BattleCompleted(battle); waited += Time.deltaTime) yield return null;
        if (BattleCompleted(battle)) battle.SendEventToChildren("BG OPEN");
    }

    internal static readonly AccessTools.FieldRef<BattleScene, bool> BattleStarted =
        AccessTools.FieldRefAccess<BattleScene, bool>("started");

    internal static readonly AccessTools.FieldRef<BattleScene, bool> BattleCompleted =
        AccessTools.FieldRefAccess<BattleScene, bool>("completed");

    /// <summary>The room's wave arena that holds the entry's boss among its waves (Bone_East_25's Battle Scene/Wave 1/Bone
    /// Hunter Throw), or null.</summary>
    /// <summary>
    /// Whether a follower leaves a room's arena to its start FSM's intro where ArenaStart.FollowerStartsArena says so.
    /// Not inlined: a twin switches it off, and the Crow Court's follower starts its first wave 8.6 s early again.
    /// </summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool WaitsForStartFsm() => true;

    private BattleScene? BossArena(string scene) => _entry == null ? null : UnityEngine.Object
        .FindObjectsByType<BattleScene>(FindObjectsSortMode.None)
        .FirstOrDefault(b => InRoom(b, scene) && HoldsBoss(b, _entry));

    private static bool HoldsBoss(BattleScene battle, BossEntry entry) =>
        battle.GetComponentsInChildren<Transform>(true).Any(t => t.name == entry.Boss);

    /// <summary>The room's own scene or one of its additive scenes (its boss scene: Bone_East_08_boss_golem).</summary>
    private static bool InRoom(Component c, string scene) =>
        c.gameObject.scene.name == scene || c.gameObject.scene.name.StartsWith(scene + "_");

    /// <summary>
    /// (coop) A held start shuts the catalog's onward objects named for the door this game's hero came in by (Onward):
    /// a battle gate by BG CLOSE, anything else switched on (the Last Judge's Gate L, Ant_19's Top Blocker), as the
    /// fight's own start would. The hold stops that start, so a way onward stayed open while the fight waited and a
    /// player could walk past the waiting boss (round three's walk-past sweep). Only what the start itself shuts is
    /// named, so the win opens it again as usual; the way in is never named, in the second player's game either. Not
    /// inlined: walk_past's twin switches it off with a patch.
    /// (0.6 enemies B) A named object none of whose copies has its parent on, but one under an off parent whose own
    /// parent is on: that parent is switched on for the hold with its other children off, and both go back when the
    /// hold ends (Disarm). The White Cloverstag's start switches on the whole Boss Scene/Gates (Control's Roar), so its
    /// onward gate's parent is off while the fight waits, and the parent alone on would shut the way in too (NOTES 1225).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void ShutsOnward() {
        if (_shutOnward || _entry?.Onward is not { Count: > 0 } onward) return;
        // (0.7.2) the hero is still at the door of a box: what is onward shuts once it is in (Tick), not in its way
        if (_entry.Area.Kind == "box" && LocalOutside()) return;
        _shutOnward = true;
        var entryGate = GameManager.SilentInstance is { } gm ? gm.entryGateName : null;
        var found = new List<GameObject>();
        foreach (var name in Onward.Shut(onward, entryGate)) {
            var inRoom = SceneObjects.Named(name).Where(go => InRoom(go.transform, _scene)).ToList();
            var live = inRoom.Where(go => ParentOn(go.transform)).ToList();
            if (live.Count == 0) {
                live = inRoom.Where(go => ParentOn(go.transform.parent)).ToList();
                foreach (var parent in live.Select(go => go.transform.parent).Distinct()) {
                    var kept = parent.Cast<Transform>().Select(c => c.gameObject)
                        .Where(c => c.activeSelf && !live.Contains(c)).ToList();
                    kept.ForEach(c => c.SetActive(false));
                    _madeOn.Add((parent.gameObject, kept));
                    parent.gameObject.SetActive(true);
                }
            }

            found.AddRange(live);
        }

        foreach (var go in found) {
            var gate = go.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "BG Control");
            if (gate != null) gate.SendEvent("BG CLOSE");
            else go.SetActive(true);
        }

        Debug.Log($"[BossRule] Holding {_entry.Boss}: shut onward from {entryGate ?? "an unknown door"}: " +
                  $"{string.Join(", ", found.Select(go => go.name))}");
    }

    private static bool ParentOn(Transform t) => t.parent == null || t.parent.gameObject.activeInHierarchy;

    /// <summary>(0.6 enemies B) Each parent ShutsOnward switched on goes off again, and its other children back on.</summary>
    private void PutBack() {
        foreach (var (parent, kept) in _madeOn) {
            if (parent != null) parent.SetActive(false);
            kept.Where(c => c != null).ToList().ForEach(c => c.SetActive(true));
        }

        _madeOn.Clear();
    }

    public void Disarm() {
        PutBack();
        if (_message != "") _sendStatus(_scene, "");
        _message = "";
        _entry = null;
        _began = null;
        _fsm = null;
        _battle = null;
        _pendingEvent = null;
        _pendingBattle = false;
        _off = false;
        _loadHeld = false;
        _followsOnceIn = false;
        Loaded.Restart();
        if (Armed == this) Armed = null;
    }

    /// <summary>
    /// Once per frame: tell the room who is missing when that changes, and let a held start go once nobody is.
    /// </summary>
    public void Tick() {
        if (_entry == null) return;
        if (_followsOnceIn && !LocalOutside()) {
            FollowStart(_entry.Scene, _entry.Flag);
            if (_entry == null) return; // it went
        }

        // (0.7.4) the fight it asked for is on, or its player died (a room change disarms the gate, and the start with it)
        if (_off && (_followed || HeroController.SilentInstance is not { cState.dead: false })) (_off, _pendingEvent) = (false, null);
        var result = Evaluate();
        // One line per held start, from the game that runs the boss (the other games hold their own arenas quietly)
        var holding = _pendingEvent != null || _pendingBattle;
        if (holding) ShutsOnward();
        var message = holding && WaitRuleOn && !result.Allowed && _client.IsSceneHost ? WaitRule.Message(result) : "";
        if (message != _message) {
            _message = message;
            _sendStatus(_scene, message);
        }

        if (!MayStart(result) || _off && !GoesOff()) return;

        if (_pendingEvent != null) {
            var held = _pendingEvent;
            _pendingEvent = null;
            Debug.Log($"[BossRule] Letting {held} go to {_fsm!.FsmName} in {_fsm.ActiveStateName}");
            Send(_fsm, held, Then(held));
        } else if (_pendingBattle) {
            _pendingBattle = false;
            _battle!.StartBattle();
        }
    }

    /// <summary>
    /// (0.7.2) What to send right after a start event that was held: what the room makes by itself after it
    /// (BossStart.ThenAfter), once this game's hero is in the arena, past the place that makes it. The Ant Trapper's first
    /// fight, one player on her trap bench before the other was in: her room was not listening as the hero fell through
    /// her Start Range, so both sat caged in her pit and she never came. None while the hero is still outside: it makes
    /// the event itself. Not inlined: trapper_bench's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private string? Then(string sent) => _entry?.Start.ThenAfter(sent) is { } then && !LocalOutside() ? then : null;

    /// <summary>A start event, and the one after it if any (<see cref="Then"/>).</summary>
    private static void Send(PlayMakerFSM fsm, string start, string? then) {
        fsm.SendEvent(start);
        if (then == null) return;
        Debug.Log($"[BossRule] Sending {then} after {start} to {fsm.FsmName} in {fsm.ActiveStateName}");
        fsm.SendEvent(then);
    }

    /// <summary>(0.7.3) A start another player's game made: this hero doesn't strike its pickup's pose.</summary>
    private static void LeaveOutPose(PlayMakerFSM fsm) {
        foreach (var play in fsm.FsmStates.SelectMany(s => s.Actions).OfType<Tk2dPlayAnimation>()) {
            if (FollowedStart.LeavesOut(play.clipName?.Value)) play.Enabled = false;
        }
    }

    private bool WaitRuleOn => _client.ServerSettings.BossWaitRule;

    private bool MayStart() => MayStart(Evaluate());

    private bool MayStart(WaitResult result) {
        if (!(WaitRuleOn ? result.Allowed : !KeepsOutsideOpen(result))) {
            Loaded.Restart();
            return false;
        }

        return !_client.IsSceneHost || !WaitsRegistered() || EveryoneHasBoss();
    }

    /// <summary>
    /// (coop) In the game that runs the boss: whether every other player in the arena has said their game has the boss,
    /// or <see cref="ReadyWait.TimeoutS"/> s passed since all were in. A slow PC loads the boss scene after its hero takes
    /// control (NOTES 302): a start then left that game without her first throws, then spawned them at once.
    /// </summary>
    private bool EveryoneHasBoss() {
        var others = Presence.Collect(_entry!, _client, _area)
            .Where(p => p.Connected && p.InArea && p.Id != Presence.LocalId).ToList();
        var inArea = others.Select(p => p.Id).ToList();
        var missing = Loaded.Missing(_scene, inArea);
        var go = Loaded.MayGo(_scene, inArea, Time.unscaledTime);
        if (missing.Count > 0 && !_loadHeld) {
            _loadHeld = true;
            Debug.Log($"[BossRule] Holding the start of {_entry!.Boss} until the games of players " +
                      $"{string.Join(", ", missing)} have it");
        }

        // (0.7.1 hits, K10) once a fight; an empty status is not sent for it, so WaitRule.Message's own line is untouched
        if (!go && Loaded.Tells(Time.unscaledTime, _loadTold)) {
            _loadTold = true;
            _sendStatus(_scene, WaitRule.LoadMessage(
                others.Where(p => missing.Contains(p.Id)).Select(p => p.Name).ToList()));
        }

        if (go && missing.Count > 0 && !_goTold) {
            _goTold = true;
            Debug.Log($"[BossRule] Starting {_entry!.Boss} without players {string.Join(", ", missing)}'s boss " +
                      $"after {ReadyWait.TimeoutS} s");
        }

        return go;
    }

    /// <summary>
    /// (0.5 enemies B) The catalog's refights are held as its start is (BossEntry.Refights): a fight after a death to the
    /// boss starts from another state of its start FSM, which BossRule let through at once, unscaled (NOTES 744). Not
    /// inlined: the boss sweep's rematch twin skips it (a skipped bool method returns false).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsRefights() => true;

    /// <summary>(0.7.4) Whether the beaten captain's opening talk stays shut (WaitRule.StaysBeaten).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // probe_captain+again switches it off with a patch (it then reads false)
    public static bool ShutsBeaten() => true;

    /// <summary>
    /// The fight's start waits for every game in the arena to have the boss. Not inlined: boss_ready's twin skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsRegistered() => true;

    /// <summary>
    /// With the wait rule off, a game that does not run the boss keeps its arena open while its player is outside it,
    /// and lets the held start go once the player walks in: an arena's own start-range check also went off in the
    /// friend's game when the scene host's player walked in (the Savage Beastfly's), so its gates shut the friend out.
    /// The scene host's game starts it, since the boss fights from there, once anyone is in (WaitRule.StaysOpen).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public bool KeepsOutsideOpen(WaitResult result) => WaitRule.StaysOpen(_client.IsSceneHost, result, !LocalOutside());

    private WaitResult Evaluate() {
        if (_area.Any(c => c == null)) _area = Presence.AreaColliders(_entry!);
        return WaitRule.Evaluate(Presence.Collect(_entry!, _client, _area));
    }

    /// <summary>
    /// The fight is on; nothing more to hold.
    /// </summary>
    private void Started(ushort? starter = null) {
        var entry = _entry!;
        var presence = Presence.Collect(entry, _client, _area);
        Debug.Log($"[BossRule] The fight with {entry.Boss} ({entry.Flag}) starts");
        Disarm();
        _began = entry;
        ShutSpot(entry);
        // The other games only let their own arena go; the boss and the server follow the scene host's game, which a
        // start that went here first is told of (Grand Mother Silk's challenge, pressed by the player whose game does
        // not run her)
        if (!_client.IsSceneHost) {
            if (WaitRule.TellsSceneHost(false, _followed)) TellSceneHost?.Invoke(entry.Scene, entry.Flag);
            return;
        }

        var others = FollowedStart.Others(presence.Where(p => p.InArea && p.Id != Presence.LocalId).Select(p => p.Id), starter);
        var localIn = presence.Any(p => p.InArea && p.Id == Presence.LocalId);
        // the server still hears of a downed player in the arena: they watch the fight then, with no limit on their wait
        ScaleBoss(entry, others.Count(id => !Presence.Down(id)) + (localIn && !Presence.Down(Presence.LocalId) ? 1 : 0));
        _fightStarted(entry, others, localIn);
    }

    /// <summary>
    /// The boss's health and phase switch points for this fight, by the host's settings and the players in the arena.
    /// Each body gets its base health from the catalog (what its room gives it at load; the game's own starting value,
    /// <c>initHp</c>, can be lower, as the Clover Dancers' 300 under their room's 580) times the multiplier, never the
    /// current health: SSMP gives a re-entered room its last stored enemy health, so scaling that would compound with
    /// every retry. SSMP's health sync gives the other games the new health.
    /// (0.7.2) A void-taken body's base also takes what the game multiplied it by as it loaded (ThreadedBy), which the
    /// base lacks: the Black Thread Skull King had 675 for two players, less than the 900 one player fights.
    /// </summary>
    private void ScaleBoss(BossEntry entry, int players) {
        var settings = _client.ServerSettings;
        var multiplier = BossScaling.Multiplier(players, settings.BossHealthPerPlayer, settings.BossHealthFixed);
        if (Math.Abs(multiplier - 1f) < 0.001f) return;

        var most = 1f;
        foreach (var body in entry.Boss.Split('|').SelectMany(SceneObjects.Named)
                     .Where(go => !go.name.EndsWith("(Clone)")).Select(HealthOf).Where(h => h != null)) {
            var threaded = ThreadedBy(body);
            body.hp = BossScaling.BodyHp(entry.BaseHp(body.gameObject.name), multiplier, threaded);
            most = Math.Max(most, threaded);
        }

        ScalePhases(entry, multiplier, most);
        Debug.Log($"[BossRule] {entry.Boss}: health x{multiplier} for {players} players" +
                  (most > 1f ? $", x{most} void-taken" : ""));
    }

    /// <summary>A body's health: its own, else the one inside it (0.7.3: the Blue Whale's is on her Head).</summary>
    private static HealthManager HealthOf(GameObject body) =>
        body.TryGetComponent<HealthManager>(out var own) ? own : body.GetComponentInChildren<HealthManager>(true);

    /// <summary>
    /// (0.7.2) What the game has multiplied this body's health by for the void (BossScaling.ThreadedMultiplier). A body
    /// whose setup has not run yet reads as not void-taken: the game multiplies the health set here once it does.
    /// </summary>
    private static float ThreadedBy(HealthManager body) =>
        CountsVoid() && body.GetComponent<BlackThreadState>() is { } state && state != null
            ? BossScaling.ThreadedMultiplier(state.IsBlackThreaded, state.useCustomHPMultiplier, state.customHPMultiplier)
            : 1f;

    /// <summary>Whether a void-taken body keeps the game's own multiplier. Not inlined: void_health's twin switches it off.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool CountsVoid() => true;

    /// <summary>
    /// The boss's phase switch points for this fight's health: each catalog phase's FSM variable, or the fixed number
    /// in its action (Fourth Chorus's), set to its base value times the multiplier; a void-taken boss's also times the
    /// game's own, where its FSM reads it from the multiplied health (BossPhase.Threaded).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    private static void ScalePhases(BossEntry entry, float multiplier, float threaded) {
        foreach (var phase in entry.Phases) {
            var fsm = SceneObjects.Named(phase.Object).Where(go => !go.name.EndsWith("(Clone)"))
                .SelectMany(go => go.GetComponents<PlayMakerFSM>()).FirstOrDefault(f => f.FsmName == phase.Fsm);
            if (fsm == null) continue;

            var value = BossScaling.ScaleThreshold(phase.Value, multiplier, threaded, phase.Threaded);
            var number = phase.Var != null
                ? fsm.FsmVariables.GetVariable(phase.Var)
                : fsm.FsmStates.FirstOrDefault(state => state.Name == phase.State)?.Actions
                    .FirstOrDefault(action => action.GetType().Name == phase.Action) is { } found
                    ? NumberIn(found, phase)
                    : null;
            switch (number) {
                case FsmInt whole:
                    whole.Value = (int) Math.Round(value, MidpointRounding.AwayFromZero);
                    break;
                case FsmFloat real:
                    real.Value = value;
                    break;
            }
        }
    }

    /// <summary>An action's number: its field, or (0.7.4) one of a method call's parameters, by the variable the call reads
    /// it from each time (FsmVar.UpdateValue).</summary>
    private static object? NumberIn(FsmStateAction action, BossPhase phase) {
        var (name, at) = phase.Slot();
        var value = action.GetType().GetField(name)?.GetValue(action);
        return at is { } i ? (value as FsmVar[])?.ElementAtOrDefault(i)?.NamedVar : value;
    }

    /// <summary>
    /// The start FSM an entry names: on an object the catalog names, with that FSM name and one of its start states;
    /// an active original before an inactive one or a pool copy.
    /// </summary>
    public static PlayMakerFSM? FindFsm(BossStart start) {
        var states = (start.State ?? "").Split('|');
        return SceneObjects.Named(start.Object!).SelectMany(go => go.GetComponents<PlayMakerFSM>())
            .Where(f => f.FsmName == start.Fsm && f.FsmStates.Any(s => states.Contains(s.Name)))
            .OrderByDescending(f => f.gameObject.activeInHierarchy)
            .ThenBy(f => f.gameObject.name.EndsWith("(Clone)"))
            .FirstOrDefault();
    }

    public static BattleScene? FindBattle(BossStart start) =>
        SceneObjects.Named(start.Object!).Select(go => go.GetComponent<BattleScene>()).Where(b => b != null)
            .OrderByDescending(b => b.gameObject.activeInHierarchy).FirstOrDefault();

    /// <summary>
    /// (coop) A fight's start (its FSM's start event in a start state, or its BattleScene's start) that comes before the
    /// 0.5 s look found it arms the gate on it, so it is held as any start: with a player in the start range as the
    /// boss scene came in, the Vampire Gnat's fight began before the look, unheld (nobody waited for the friend) and at
    /// its base health and switch points. The FSM's name is compared first: this runs for every FSM event until a gate
    /// is armed in a boss room.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static StartGate? ArmOnStart(Fsm? fsm, FsmEvent? fsmEvent, BattleScene? battle) {
        if (Unarmed is not { } unarmed) return null;
        var entries = unarmed.Entries;
        for (var i = 0; i < entries.Count; i++) {
            var entry = entries[i];
            var start = entry.Start;
            if (battle != null) {
                if (start.Kind != "battleScene" || !SceneObjects.Is(battle.gameObject, start.Object!)) continue;
                unarmed.Gate.Arm(entry, null, battle);
                return Armed;
            }

            if (start.Kind == "battleScene" || fsm == null || fsmEvent == null || start.Fsm != fsm.Name ||
                fsm.Owner is not PlayMakerFSM owner ||
                !entry.Holds(fsm.ActiveStateName, fsmEvent.Name, entry.Refights is { Count: > 0 } && HoldsRefights()) ||
                !SceneObjects.Is(owner.gameObject, start.Object!)) {
                continue;
            }

            unarmed.Gate.Arm(entry, owner, null);
            return Armed;
        }

        return null;
    }

    /// <summary>
    /// (0.7.4) A start this game's player made for a boss that is off here is kept (OffStart), as any held start is; true
    /// if so. One whose act took the hero (the catalog's release) gives it back here at once, whatever the other games
    /// do: her roar holds and frees every hero alike once the fight is on.
    /// </summary>
    private bool KeepsOff(string fsmEvent) {
        if (_fsm == null || _entry == null || !OffStart.Takes(_entry.Start, fsmEvent, _fsm.gameObject.activeInHierarchy)) return false;
        if (!_off && !_followed) {
            (_off, _offTold, _pendingEvent) = (true, null, fsmEvent);
            Debug.Log($"[BossRule] Keeping {fsmEvent} for {_entry.Boss}, which another game runs");
        }

        if (_entry.Release) Release("its start goes to the game that runs the boss");
        return true;
    }

    /// <summary>(0.7.4) A start kept for a boss that is off here, everyone in: the running game is told, whose own start
    /// runs (FollowOtherStart), until the fight is on. True once this game runs the boss and it waits for that start: the
    /// start goes to it as any held one (the player whose game ran the room left).</summary>
    private bool GoesOff() {
        if (_client.IsSceneHost) {
            if (_fsm is not { gameObject.activeInHierarchy: true } || _entry!.WaitingIn(_fsm.ActiveStateName, _refights) == null) return false;
            _off = false;
            return true;
        }

        if (OffStart.TellsNow(Time.unscaledTime, _offTold)) {
            _offTold = Time.unscaledTime;
            Debug.Log($"[BossRule] Telling the game that runs {_entry!.Boss} of {_pendingEvent}");
            TellSceneHost?.Invoke(_entry.Scene, _entry.Flag);
        }

        return false;
    }

    /// <summary>(0.7.4) The fight is on: the spot of its challenge takes no press here either (OffStart.ShutsSpot), by the
    /// game's own switch; a challenge under way at it ends by itself.</summary>
    private static void ShutSpot(BossEntry entry) {
        if (!entry.Release || entry.Start.From is not { } spot || !OffStart.ShutsSpot()) return;
        foreach (var press in SceneObjects.Named(spot).SelectMany(go => go.GetComponents<InteractableBase>())) {
            press.Deactivate(false);
            Debug.Log($"[BossRule] {spot} goes off: the fight with {entry.Boss} is on");
        }
    }

    /// <summary>Prefix on <c>EventRegister.SendEvent(int, GameObject)</c>: a boss that is off hears nothing by name. The
    /// one that takes the name is short enough to be inlined past a patch.</summary>
    public static void RegisterPrefix(int eventNameHash) {
        if (Armed is { _entry.Start: { From: not null, FirstEvent: { } start } } gate && start.GetHashCode() == eventNameHash) gate.KeepsOff(start);
    }

    /// <summary>
    /// Prefix on <c>Fsm.ProcessEvent(FsmEvent, FsmEventData)</c>: swallow a start event while players are missing.
    /// </summary>
    public static bool ProcessEventPrefix(Fsm __instance, FsmEvent fsmEvent) {
        if (fsmEvent?.Name == "CATCH" && ShutsBeaten() &&
            WaitRule.StaysBeaten(__instance.GameObjectName, fsmEvent.Name, PlayerData.instance.upgradedSeafarerCrest)) {
            Debug.Log("[BossRule] The beaten captain's opening talk stays shut: his crest is had");
            return false;
        }

        var gate = Armed ?? (Unarmed == null ? null : ArmOnStart(__instance, fsmEvent, null));
        if (gate?._fsm == null || fsmEvent == null || __instance != gate._fsm.Fsm && __instance.Name != gate._fsm.FsmName) return true;
        if (__instance == gate._fsm.Fsm && gate.KeepsOff(fsmEvent.Name)) return false;
        if (!gate._entry!.Holds(__instance.ActiveStateName, fsmEvent.Name, gate._refights)) return true;
        if (__instance != gate._fsm.Fsm) {
            if (__instance.Owner is not PlayMakerFSM live || live.gameObject.name != gate._fsm.gameObject.name ||
                !WaitRule.HoldsCopys(gate._fsm.gameObject.activeInHierarchy, live.gameObject.activeInHierarchy, live.gameObject.name)) return true;
            gate._fsm = live;
            Debug.Log($"[BossRule] The start of {gate._entry.Boss} is held on {live.transform.root.name}'s {live.gameObject.name} now");
        }

        if (gate.MayStart()) {
            gate.Started();
            return true;
        }

        gate._pendingEvent = fsmEvent.Name;
        Debug.Log($"[BossRule] Holding {fsmEvent.Name} in {__instance.ActiveStateName} of {__instance.Name}");
        gate.ShutsOnward();
        if (gate._entry!.Release) Release("the fight's start waits for the players not in yet");
        return false;
    }

    /// <summary>
    /// Prefix on <c>BattleScene.StartBattle</c>: hold a wave arena's start while players are missing.
    /// </summary>
    public static bool StartBattlePrefix(BattleScene __instance) {
        var gate = Armed ?? (Unarmed == null ? null : ArmOnStart(null, null, __instance));
        if (gate?._battle == null || __instance != gate._battle) return true;

        if (gate.MayStart()) {
            gate.Started();
            return true;
        }

        gate._pendingBattle = true;
        gate.ShutsOnward();
        return false;
    }
}
