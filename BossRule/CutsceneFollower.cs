using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// The catalog's cutscenes (cutscenes.json) played together by the players in a room. Each game runs its own cutscene
/// FSM on its own hero; each state one game's FSM enters on its own, from the cutscene's start on, goes to the other games
/// in the room (a numbered <see cref="CutsceneState"/>), and moves their FSM there when its <see cref="CutsceneRun"/> says
/// so. Without it a cutscene played only in the game whose player set it off: a trigger
/// its hero touched, a talk, a bind or a Needolin only that game heard.
/// </summary>
internal sealed class CutsceneFollower {
    private readonly IReadOnlyList<CutsceneEntry> _catalog;
    private readonly Action<string, string, string, ushort, string> _send;
    private readonly Func<bool> _runsBoss;
    private readonly List<Watched> _watched = new();
    private string? _scene;
    private float _nextFind;
    private static bool _partLoaded;

    // Set while this game's FSM goes to a state another game's entered, so that state is not sent back
    private static bool _following;

    // (0.5.1 world B) This game's FSMs in a one-choice run it follows: their own players' presses are held (InputPrefix)
    private static readonly HashSet<Fsm> Held = new();

    // (0.5.1 world B) An ending another game chose, due here (this game elsewhere), until it plays or its time is up
    private static EndingRule.Ending? _endingDue;
    private static float _endingUntil;
    private const float EndingWaitS = 60f;

    /// <summary>(0.4 world Task 17) A heart's reward held in a game that followed its run (MemoryReward).</summary>
    internal static readonly MemoryReward Reward = new();

    // (0.7.1 World) This game's hero held by a cutscene it follows: safe until control is back
    private static readonly HeldSafe Safe = new(on => {
        if (HeroController.SilentInstance is not { } hero) return;
        if (!on) hero.RemoveInvulnerabilitySource(SafeSource);
        else if (SafeWhileHeld()) hero.AddInvulnerabilitySource(SafeSource);
    });
    private static readonly object SafeSource = new();

    // (0.7.2) This game's hero kept held behind the film of a scene it follows
    private FilmHold _film = new();

    private sealed class Watched {
        public CutsceneEntry Entry = null!;
        public PlayMakerFSM? Fsm;
        public PlayMakerFSM? Other;  // (0.7.3) the same scene on the boss, or on SSMP's copy of it: the one that is off
        public PlayMakerFSM? Freed;  // the one whose waits for the copy's clips were left out (LeaveOutWaits)
        public CutsceneRun Run = null!;
        public Action<FsmState>? Handler;
    }

    /// <param name="send">Sends that this room's cutscene (scene, name) entered a state, the run's how-manyth told, and a
    /// trip's place.</param>
    /// <param name="runsBoss">Whether this game runs the room's enemies and boss (SSMP's scene host).</param>
    public CutsceneFollower(IReadOnlyList<CutsceneEntry> catalog, Action<string, string, string, ushort, string> send,
        Func<bool> runsBoss) {
        _catalog = catalog;
        _send = send;
        _runsBoss = runsBoss;
    }

    /// <summary>
    /// Once per frame: a new room's cutscenes are watched, each once its object has loaded (a room's parts can load a
    /// moment after it).
    /// </summary>
    public void Tick() {
        OpenScreens.Tick();
        if (_endingDue != null) PlayDueEnding();
        if (_pay != null) GivePay();
        if (RepairDue) RepairHearts();
        if (HoldsThroughFilms()) HoldThroughFilm();
        if (HeroController.SilentInstance is { } held) Safe.Frame(held.acceptingInput, held.cState.dead, Time.unscaledTime);
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            Stop();
            _scene = scene;
            Reward.Moved(scene);
            _hadAtEntry = scene != null && PlayerData.instance is { } pd && HeartRepair.Had(scene, pd.GetBool);
            if (scene == null) return;
            // (0.7.1 World, S34) a save loaded inside a heart's memory has no run there: each game that continued in it
            // added a heart of its own (lace_heart "quit": 0 to 2). Its add is asked of the server as a run's is
            if (Reward.Held == null && HoldsInMemory() && CutsceneCatalog.HeartOf(_catalog, scene) is { } heart) {
                HoldReward(heart, HeartGrants.Me);
            }
            foreach (var entry in CutsceneCatalog.InRoom(_catalog, scene).Where(e => e.Follow && (!e.KeepsHero || FollowsRides())
                         && (!e.OneChoice || FollowsChoices()) && (!e.Trip || Trip.TakesAlong()))) {
                _watched.Add(new Watched {
                    Entry = entry, Run = new CutsceneRun(entry.Start, entry.Skip, entry.BossTells, entry.OneChoice, entry.TakenOver)
                });
            }
        }

        foreach (var w in _watched) {
            if (w.Fsm != null && w.Run.TakesOver(_runsBoss(), w.Fsm.ActiveStateName) is { } again && PlaysAgain()) {
                Debug.Log($"[BossRule] The cutscene {w.Entry.Name}: this game runs the boss now, {w.Fsm.ActiveStateName} goes back to {again}");
                w.Fsm.SetState(again);
            }

            if (w.Fsm != null && w.Entry.OnCopy && w.Run.BackToMessage(w.Fsm.ActiveStateName) && KeepsMessage()) {
                // closed as the machine started: its end was told to nobody
                var up = GameObject.Find("UI Msg Crest Evolve(Clone)") != null;
                Debug.Log($"[BossRule] The cutscene {w.Entry.Name}: this game runs the boss now, its player's message is " +
                          $"{(up ? "still to be closed" : "closed")}");
                // the message is up already: only its end is waited for
                foreach (var action in w.Fsm.Fsm.GetState(CutsceneRun.Message).Actions) action.Enabled = false;
                w.Fsm.SetState(up ? CutsceneRun.Message : CutsceneRun.MessageClosed);
            }
        }

        // a room's look for its cutscene FSMs reads every FSM loaded: at most twice a second until all are found, and at
        // once when a part of the room has loaded (PartLoaded)
        TakeLiveOnes();
        if ((Time.unscaledTime < _nextFind && !_partLoaded) || _watched.All(Found)) return;
        _partLoaded = false;
        _nextFind = Time.unscaledTime + 0.5f;
        foreach (var w in _watched.Where(w => !Found(w))) {
            var at = Find(w.Entry);
            var live = w.Fsm != null ? w.Fsm : at.FirstOrDefault();
            w.Other = at.FirstOrDefault(f => f != live);
            if (w.Fsm != null || at.Count == 0) continue;
            var fsm = at[0];
            w.Fsm = fsm;
            Debug.Log($"[BossRule] The cutscene {w.Entry.Name} is watched ({fsm.ActiveStateName}, its run " +
                      $"{(w.Run.Started ? w.Run.Leads ? "leading" : "following" : "not started")})");
            w.Handler = state => {
                if (w.Run.Entered(state.Name, _following, _runsBoss() && TellsBossMoves())) {
                    _send(_scene!, w.Entry.Name, state.Name, w.Run.Sent, w.Entry.Trip ? Trip.Place(fsm) : "");
                    // (0.7 sounds B, NOTES 2154) this game leads a heart's run: its +1 is asked of the server too
                    if (w.Run.Sent == 1 && w.Run.Leads) HoldReward(w.Entry, HeartGrants.Me);
                }
                // (a crest cancelled by a hit on its setter at the stab ends at Cancel, giving only the setter back)
                var ends = state.Name == w.Entry.Release || state.Name == w.Entry.Cancel;
                if (ends) Safe.End();
                if (w.Run.Started && w.Run.GivesBack(_runsBoss()) && ends) {
                    if (w.Fsm != null) Unblock(w.Fsm.gameObject);
                    Release(w.Entry, state.Name);
                }
                // the cutscene is over: what its FSM does next (the Seamstress's next talk) is each game's own
                if (w.Run.Started && ends && EndsAtRelease()) {
                    if (w.Fsm != null) Held.Remove(w.Fsm.Fsm);
                    w.Run = new CutsceneRun(w.Entry.Start, w.Entry.Skip, w.Entry.BossTells, w.Entry.OneChoice, w.Entry.TakenOver);
                }
            };
            fsm.Fsm.StateChanged += w.Handler;
        }
    }

    /// <summary>(0.7.3, NOTES 3767) SceneManager.sceneLoaded: a scene that starts right as its part of the room loads was
    /// over its start by the next look, so this game told nobody of it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // probe_part_loaded's red switches it off with a patch
    public static void PartLoaded() => _partLoaded = true;

    /// <summary>Whether all of a scene's FSMs in this room are found: one, or for one on a boss SSMP copies both the
    /// boss's own and the copy's.</summary>
    private static bool Found(Watched w) => w.Fsm != null && (w.Other != null || !w.Entry.OnCopy || !LooksOnCopies());

    /// <summary>(0.7.3) A scene on a boss is watched on whichever of the boss and SSMP's copy is on in this game now: the
    /// copy is made after the room, and the two change places when another game takes the room over. Its waits for the
    /// copy's clips go once it is on: a machine that never ran loads its actions anew as it wakes.</summary>
    private void TakeLiveOnes() {
        foreach (var w in _watched) {
            if (w.Entry.OnCopy && w.Fsm != null && w.Fsm != w.Freed && w.Fsm.gameObject.activeInHierarchy) {
                w.Freed = w.Fsm;
                StartleFollow.LeaveOutWaits(w.Fsm);
            }

            if (w.Other == null || w.Fsm == null || w.Fsm.gameObject.activeInHierarchy ||
                !w.Other.gameObject.activeInHierarchy) continue;
            w.Fsm.Fsm.StateChanged -= w.Handler;
            w.Other.Fsm.StateChanged += w.Handler;
            (w.Fsm, w.Other) = (w.Other, w.Fsm);
            StartleFollow.LeaveOutWaits(w.Freed = w.Fsm);
            Debug.Log($"[BossRule] The cutscene {w.Entry.Name} is watched on {PathOf(w.Fsm.transform)} now");
        }
    }

    /// <summary>(0.7.4) Whether a takeover leaves a crest's message with the player who has it up.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // probe_captain+message switches it off with a patch (it then reads false)
    public static bool KeepsMessage() => true;

    /// <summary>(0.7.3) Whether a boss's scenes are found on SSMP's copy of the boss (CutsceneEntry.OnCopy).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // probe_captain's twin switches it off with a patch (it then reads false)
    public static bool LooksOnCopies() => true;

    /// <summary>(0.7.2) What a scene cut off (a talk's reward) gives the hero back behind the scene's film: taken again
    /// before <see cref="Safe"/> sees it, so that player stays safe too (FilmHold).</summary>
    private void HoldThroughFilm() {
        if (HeroController.SilentInstance is not { cState: { dead: false, transitioning: false } } hero ||
            GameManager.SilentInstance is not { } gm) return;
        var film = gm.GameState == GlobalEnums.GameState.CUTSCENE &&
                   _watched.Any(w => w.Run is { Started: true, Leads: false } && !w.Entry.KeepsHero);
        switch (_film.Frame(film, gm.GameState == GlobalEnums.GameState.PLAYING, hero.acceptingInput)) {
            case FilmHold.Act.Take:
                hero.RelinquishControl();
                Debug.Log("[BossRule] This game's hero got control behind another player's film: held till it ends");
                break;
            case FilmHold.Act.GiveBack:
                hero.StartAnimationControl();
                hero.RegainControl();
                Debug.Log("[BossRule] The film is over in this room: this game's hero is given back");
                break;
        }
    }

    /// <summary>(0.7.2) Whether a hero given back behind a followed film is taken again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // cutscene_follow+film switches it off with a patch (it then reads false)
    public static bool HoldsThroughFilms() => true;

    /// <summary>The room changed or the connection ended: nothing is watched.</summary>
    public void Stop() {
        foreach (var w in _watched.Where(w => w.Fsm != null)) w.Fsm!.Fsm.StateChanged -= w.Handler;
        _watched.Clear();
        Held.Clear();
        Safe.End();
        _film = new FilmHold();  // a room change gives its hero back itself
        _scene = null;
    }

    /// <summary>Another game in this room sent that its cutscene (by name) entered a state, its run's seq-th told.</summary>
    public void Received(string scene, string name, string state, ushort seq, ushort from = 0, string to = "") {
        if (scene != _scene) {
            // (0.5.1 world B) her ending, chosen in another game, while this game's player is elsewhere
            if (EndingRule.Elsewhere(name, state) is { } ending && EndingRule.Plays(_scene, scene, ending) && PlaysEndingElsewhere()) {
                _endingDue = ending;
                _endingUntil = Time.unscaledTime + EndingWaitS;
                Debug.Log($"[BossRule] Another game's {state} ({scene}): {ending.Scene} plays here too");
            }
            return;
        }
        if (_watched.FirstOrDefault(w => w.Entry.Name == name && w.Fsm != null) is { } watched) {
            GhostSights.SceneState(watched.Fsm!, state);
            Follow(watched.Fsm!, watched.Run, seq, state, watched.Entry, _runsBoss(), from, to);
        }
    }

    /// <summary>
    /// This game's cutscene FSM goes to the state another game's entered, when its run says so (a start it has not made, or
    /// a later state it has not entered).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Follow(PlayMakerFSM fsm, CutsceneRun run, ushort seq, string state, CutsceneEntry? entry = null,
        bool runsBoss = false, ushort leader = 0, string to = "") {
        // an FSM off in this game (the opening's, once this game's values say it played) never runs on to its end, so its
        // follow would hold this game's hero for good
        if (!fsm.isActiveAndEnabled) {
            // (0.4 world Task 17 Step 4) a boss's memory: this game's FSM is SSMP's copy of a boss the scene host runs,
            // so this game goes into the memory itself, by the scene change the leader's state makes (the Widow's)
            if (CutsceneEnter.Due(entry?.Enter, state, fsm.isActiveAndEnabled) && !MidRoomChange() &&
                GameManager.SilentInstance is { } gm) {
                // (0.7.4) a dead player's respawn, a room change of its own, came inside this one: no hero, for good
                if (Dead()) {
                    Debug.Log($"[BossRule] The cutscene {entry!.Name} finds this player dead: {state} not followed");
                    return;
                }

                Debug.Log($"[BossRule] The cutscene {entry!.Name}: another game's {state} goes into " +
                          $"{entry.Enter!.Scene} here too");
                gm.BeginSceneTransition(new GameManager.SceneLoadInfo {
                    SceneName = entry.Enter.Scene,
                    EntryGateName = entry.Enter.Gate,
                    EntryDelay = 0f,
                    Visualization = GameManager.SceneLoadVisualizations.Default,
                    PreventCameraFadeOut = false
                });
                return;
            }

            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) is off: {state} not followed");
            return;
        }

        // a crest reloads its room in each game, and the leader's can end its reload and tell Set Return while this
        // one's is under way (seen under lag): an FSM is not set in the middle of its room change, and this game's
        // own entry plays the rest
        if (MidRoomChange()) {
            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) between rooms: " +
                      $"{state} not followed");
            return;
        }

        // (0.7.3) a trip under way here goes on by its own timers; two picked at once: this game's gives way, or stays
        if (entry?.Trip == true && run.Started) {
            run.Follows(seq, state, fsm.ActiveStateName, runsBoss);
            if (!run.Leads) Trip.SetPlace(fsm, to);
            return;
        }

        if (!run.Follows(seq, state, fsm.ActiveStateName, runsBoss)) {
            // a choice made here in the same moment as the scene host's, already past its start: it gave way, held now
            if (run.HoldsInput) Held.Add(fsm.Fsm);
            if (entry?.FightStarts == true && run.StartedByFight(state, fsm.ActiveStateName)) {
                TakeHero(entry);
                run.HeroTaken = true;
            }
            return;
        }

        // a ride whose states would take this game's hero along (the caravan's fade and room change): what the room shows
        if (entry?.LeaveAt is { Count: > 0 } leaveAt) {
            RideLeave.Told(fsm, state, leaveAt.Contains(state));
            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) plays another game's {state} here");
            return;
        }

        var starting = !run.Started;
        if (starting && OwnSeen.Saw(entry)) {
            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}): this player has seen it, " +
                      $"{state} not followed");
            return;
        }

        if (starting && Down()) {
            Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) finds this player down: " +
                      $"{state} not followed");
            return;
        }

        if (entry?.ByDoor == true) {
            LeaveByDoor(fsm);
            return;
        }

        if (entry?.Trip == true) {
            Trip.LetsGo();
            Trip.SetPlace(fsm, to);
            state = TripRule.OwnState(state);
        }

        var keepsHero = entry?.KeepsHero == true;  // a ride is its rider's: this game's hero stays its player's
        _following = true;
        try {
            // the setter's own walk up to it (a shrine's interaction) took that hero's control before the start: this
            // game's hero stops with it; the cutscene's end gives both back (the shrine's Set Finished)
            if (starting && !keepsHero && HeroController.SilentInstance is { } hero) {
                OpenScreens.Close(fsm.gameObject);
                hero.RelinquishControl();
                Safe.Hold(hero.acceptingInput, Time.unscaledTime);
                if (entry?.Gather is { } region) GatherAt(fsm, region);
            }
            if (starting && entry != null) {
                HoldReward(entry, leader);
            }
            if (!keepsHero) CloseMessages();
            if (starting && entry?.RoomPart == true) RoomPart.Take(fsm);
            fsm.SetState(state);
            if (run.HoldsInput) Held.Add(fsm.Fsm);
        } finally {
            _following = false;
        }

        Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) follows another game's to {state}");
    }

    /// <summary>
    /// (0.7.2) Whether this game's player is dead, or down and waiting for a friend: no scene starts on them. Their wait
    /// ends at their bench, a room change of its own: in the middle of the Citadel gate's film, whose next room the game
    /// held half loaded, it never ended.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // cutscene_follow+down switches it off with a patch (it then reads false)
    public static bool Down() => Spectate.Watching || Ghosts.Here || Dead();

    [MethodImpl(MethodImplOptions.NoInlining)] // widow_memory+dead switches it off with a patch
    public static bool Dead() => HeroController.SilentInstance is { cState.dead: true };

    /// <summary>(0.7.2) This game's hero held for a scene no press of its player started; the release gives it back.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void TakeHero(CutsceneEntry entry) {
        if (HeroController.SilentInstance is not { acceptingInput: true, cState: { dead: false, transitioning: false } } hero) return;
        OpenScreens.CloseInventory();
        hero.RelinquishControl();
        Safe.Hold(hero.acceptingInput, Time.unscaledTime);
        Debug.Log($"[BossRule] The cutscene {entry.Name}, set off by another player, takes this game's hero");
    }

    /// <summary>
    /// (0.7.2) This game's player goes through the door whose room change plays the cutscene (the Citadel's arrival), as
    /// if they had walked into it: the door starts this game's own FSM, and its end lets this game's room change finish.
    /// </summary>
    private static void LeaveByDoor(PlayMakerFSM fsm) {
        var door = TransitionPoint.TransitionPoints.FirstOrDefault(p =>
            p != null && p.cutsceneFsmHolder != null && p.cutsceneFsmHolder.ReferencedGameObject == fsm.gameObject);
        if (door == null) {
            Debug.LogWarning($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) has no door here: not followed");
            return;
        }

        _following = true;
        try {
            CloseMessages();
            OpenScreens.Close(fsm.gameObject);
            door.activated = true;
            door.DoFadeOut();
            door.DoSceneTransition(doFade: true);
        } finally {
            _following = false;
        }

        Debug.Log($"[BossRule] The cutscene {fsm.gameObject.name} ({fsm.FsmName}) follows another game's through {door.name}");
    }

    /// <summary>
    /// (0.7.2) This game's hero, elsewhere in the room, brought to where the cutscene plays: onto the ground under the
    /// middle of the region its FSM itself looks for a hero in (<paramref name="region"/>: that variable's name).
    /// (0.7.3) Or to the room's object of that name, a place without a region: only a player not near it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void GatherAt(PlayMakerFSM fsm, string region) {
        if (HeroController.SilentInstance is not { } hero) return;
        var here = (Vector2) hero.transform.position;
        var at = fsm.FsmVariables.FindFsmGameObject(region)?.Value;
        if (at == null && GameObject.Find(region) is { } place) {
            var off = here - (Vector2) place.transform.position;
            if (Mathf.Abs(off.x) > 20 || Mathf.Abs(off.y) > 6) Bring(hero, here, place.transform.position);
            return;
        }

        if (at == null || !at.TryGetComponent<Collider2D>(out var box)) {
            Debug.LogWarning($"[BossRule] No region {region} in {fsm.gameObject.name}: this player stays where they are");
            return;
        }

        if (at.TryGetComponent<TrackTriggerObjects>(out var inside) ? inside.IsInside : box.OverlapPoint(here)) return;
        Bring(hero, here, box.bounds.center);
    }

    private static void Bring(HeroController hero, Vector2 here, Vector2 to) {
        hero.transform.SetPosition2D(hero.FindGroundPoint(to, useExtended: true));
        if (GameCameras.SilentInstance is { } cameras) cameras.cameraController.PositionToHeroInstant(forceDirect: false);
        Debug.Log($"[BossRule] This player was brought from {here} to {(Vector2) hero.transform.position} for the cutscene");
    }

    /// <summary>
    /// The messages up in this game (a crest's, an item's, a skill's) closed as their end closes them: the setter's
    /// game closed its own and went on. Left up, a crest's message was torn down by its room's reload before it ended,
    /// and its pause of pickups, the inventory and the pause menu stayed (UIMsgProxy.SetIsInMsg(false) never ran).
    /// (0.7.1 sounds B) A skill's or an ability's also blocks the hero's input until that end: taken off here, or this
    /// game's hero could not move after a shrine until it left the room.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void CloseMessages() {
        // a message's object is active only while it shows (UIMsgBase.DoMsg turns it off at its end)
        foreach (var msg in UnityEngine.Object.FindObjectsByType<UIMsgProxy>(FindObjectsSortMode.None)) {
            msg.StopAllCoroutines();
            msg.SetIsInMsg(false);
            if (HeroController.SilentInstance is { } hero) hero.RemoveInputBlocker(msg);
            msg.gameObject.SetActive(false);
        }
    }

    /// <summary>(0.7.1 World) Whether a player a followed cutscene holds takes no enemy hit (HeldSafe).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // cutscene_safe's twin switches it off with a patch (it then reads false)
    public static bool SafeWhileHeld() => true;

    /// <summary>
    /// Whether a run ends at its release state. An NPC's cutscene FSM is the NPC's whole life (the Seamstress's
    /// Dialogue): a run that went on told her next talk to the other games, which followed it, its lines on their
    /// screens and their heroes held.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch (it then reads false)
    public static bool EndsAtRelease() => true;

    /// <summary>
    /// (0.4 world Task 17; 0.7 sounds B, NOTES 2154) HeroController.AddToMaxSilkRegen in a game in a heart's run, led or
    /// followed: each game's heart adds one as its hero comes back (Silk Heart Memory Return), and the additive share
    /// doubled it (heart4: 0 to 2). Not added here: asked of the server, whose first grant of the run gives it, in the
    /// game whose return set the win flag (HeartGrants). Not connected: added as the game alone adds it.
    /// </summary>
    public static bool RewardPrefix(int amount) {
        // (0.7 sounds B, NOTES 2109) a heart the save already had as this game came into its memory, added again: a
        // friend's own respawn point inside the memory brings its game back in alone after the shared save has the heart,
        // and its walk out added a second (sb-mrlwalk-3). The game alone sets the flag inside, just before the add, and
        // never runs that memory again
        if (!_giving && _hadAtEntry && SkipsHadHeart()) {
            Debug.Log("[BossRule] A heart's add skipped: this memory's heart is already in the save");
            return false;
        }

        if (_giving || Reward.Held is not { } held || !OneReward() || _run is not { } run || run.Name != held) return true;
        if (SendReward?.Invoke(BossPacketId.RewardAsk, new RewardRun { Name = held, Leader = run.Leader }) != true) return true;
        _asked[held] = run;
        Debug.Log($"[BossRule] The cutscene {held}'s reward (silkRegenMax +{amount}) asked of the server");
        return false;
    }

    /// <summary>(0.7 sounds B, NOTES 2154) Sends a heart run's ask or "given" to the server; false when not connected.</summary>
    internal static Func<BossPacketId, RewardRun, bool>? SendReward;

    private static (string Name, ushort Leader, int Target)? _run;
    private static bool _hadAtEntry;
    private static readonly Dictionary<string, (string Name, ushort Leader, int Target)> _asked = new();
    private static (string Name, ushort Leader, int Target)? _pay;
    private static bool _giving;

    /// <summary>This game's run of a heart started (leader: HeartGrants.Me when this game leads): its +1 is held, to give
    /// up to the value at the start + 1.</summary>
    private static void HoldReward(CutsceneEntry entry, ushort leader) {
        Reward.Followed(entry);
        if (entry.OneReward && PlayerData.instance is { } pd) _run = (entry.Name, leader, pd.silkRegenMax + 1);
    }

    /// <summary>(0.7 sounds B, NOTES 2154) The server granted this game's ask: it gives, once its hero is in play.</summary>
    public static void Granted(string name) {
        if (_asked.TryGetValue(name, out var run)) _pay = run;
        else Debug.Log($"[BossRule] The cutscene {name}'s grant came with no ask from this game");
    }

    /// <summary>A grant given once this game's hero is in play (one can come between rooms), up to its value, then told.
    /// </summary>
    private static void GivePay() {
        if (_pay is not { } pay || PlayerData.instance is not { } pd || HeroController.SilentInstance is not { } hero) return;
        _pay = null;
        _asked.Remove(pay.Name);
        var before = pd.silkRegenMax;
        var n = MemoryReward.ToGive(pay.Target, before, GivesToValue());
        if (n > 0 && GivesGranted()) {
            _giving = true;
            try {
                hero.AddToMaxSilkRegen(n);
            } finally {
                _giving = false;
            }
        }
        SendReward?.Invoke(BossPacketId.RewardGiven, new RewardRun { Name = pay.Name, Leader = pay.Leader });
        Debug.Log($"[BossRule] The cutscene {pay.Name}'s reward granted here: silkRegenMax {before} -> " +
                  $"{pd.silkRegenMax} (up to {pay.Target})");
    }

    /// <summary>(0.7 sounds B, NOTES 2154) The server told this game, the host's own, to give back a lost heart.</summary>
    internal static bool RepairDue;

    /// <summary>Given once this game's hero is in play: silkRegenMax up to the count of the read hearts' flags.</summary>
    private static void RepairHearts() {
        if (PlayerData.instance is not { } pd || HeroController.SilentInstance is not { } hero) return;
        RepairDue = false;
        var flags = HeartRepair.Flags.Count(pd.GetBool);
        var before = pd.silkRegenMax;
        var n = HeartRepair.ToRepair(before, flags);
        if (n <= 0 || !RepairsHearts()) return;
        _giving = true;
        try {
            hero.AddToMaxSilkRegen(n);
        } finally {
            _giving = false;
        }
        Debug.Log($"[BossRule] A Silk Heart this save lost given back: silkRegenMax {before} -> {pd.silkRegenMax} " +
                  $"({flags} of the hearts' flags)");
        if (_run is { } held) _run = (held.Name, held.Leader, held.Target + n);  // another heart's: this run's comes on top
    }

    /// <summary>(0.7 sounds B, NOTES 2154) Whether the host's game gives back a heart a 0.6 save lost.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // memory_reward_leave's leg C red switches it off with a patch
    public static bool RepairsHearts() => true;

    /// <summary>(0.7 sounds B, NOTES 2109) Whether a heart's add inside its memory is skipped once its flag is set.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // memory_reward_leave's leg D red switches it off with a patch
    public static bool SkipsHadHeart() => true;

    /// <summary>(0.7.1 World, S34) Whether a game in a heart's memory with no run holds its add for the server.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // lace_heart's quit red switches it off with a patch (it then reads false)
    public static bool HoldsInMemory() => true;

    /// <summary>(0.7 sounds B, NOTES 2154) Whether a granted game gives the heart's +1.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // memory_reward_leave's twin switches it off with a patch (it then reads false)
    public static bool GivesGranted() => true;

    /// <summary>(0.7 sounds B, NOTES 2149) Whether a grant gives up to its value (off: one more, a passed grant's
    /// double).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check switches it off with a patch
    public static bool GivesToValue() => true;

    /// <summary>Whether a followed heart's reward is its leader's alone (0.4 world Task 17).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // memory_follow's twin switches it off with a patch (it then reads false)
    public static bool OneReward() => true;

    /// <summary>(0.5 enemies B) Whether the game that runs the room's boss tells the boss_tells states it reached as a
    /// follower (the First Sinner's landing, which the other games' copies of her never make).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // the cutscene probe's twin (--skip) switches it off (it then reads false)
    public static bool TellsBossMoves() => true;

    /// <summary>(0.7.4, NOTES 4104) Whether a game that takes the boss over in the middle of its entrance plays that again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // sinner_leave's twin switches it off with a patch (it then reads false)
    public static bool PlaysAgain() => true;

    /// <summary>(0.5.1 world B) Whether the one-choice cutscenes (Grand Mother Silk's ending) are followed: a game whose
    /// player chose nothing waited at her Bind Or Needolin while the chooser's game played its ending (probe_snare_fight).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // snare_ending's twin switches it off with a patch (it then reads false)
    public static bool FollowsChoices() => true;

    /// <summary>(0.5.1 world B) Whether a following game's own presses are held in a one-choice run: her Needolin states
    /// cancel when this game's Needolin is not held, dropping the follower back to her Snare Prompt.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // snare_ending's second twin switches it off with a patch (it then reads false)
    public static bool HoldsFollowerInput() => true;

    /// <summary>(0.5.1 world B) A ListenForDreamNail's or ListenForCast's update: none in an FSM this game follows in a
    /// one-choice run (its player's press, or its Needolin let go, is not this game's choice).</summary>
    public static bool InputPrefix(FsmStateAction __instance) =>
        !(Held.Count > 0 && Held.Contains(__instance.Fsm) && HoldsFollowerInput());

    /// <summary>(0.5.1 world B) Whether a game elsewhere plays the ending another game chose (EndingRule).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // snare_elsewhere's twin switches it off with a patch (it then reads false)
    public static bool PlaysEndingElsewhere() => true;

    /// <summary>(0.5.1 world B) The ending due here, once this game is in play (not mid room change): what its Death
    /// Sequence's To End Cinematic state does in the chooser's game. Dropped after EndingWaitS.</summary>
    private static void PlayDueEnding() {
        var ending = _endingDue!;
        if (Time.unscaledTime > _endingUntil) {
            _endingDue = null;
            Debug.LogWarning($"[BossRule] {ending.Scene} did not play here: this game was not in play for {EndingWaitS} s");
            return;
        }

        // its own ending took this game to the cinematic while this one waited
        if (GameManager.SilentInstance?.sceneName == ending.Scene) {
            _endingDue = null;
            return;
        }

        if (MidRoomChange() || HeroController.SilentInstance == null || PlayerData.instance == null ||
            GameManager.SilentInstance is not { GameState: GlobalEnums.GameState.PLAYING } gm) return;
        _endingDue = null;
        try {
            var pd = PlayerData.instance;
            pd.SetBool("isInvincible", false);
            if (ending.Key != null) {
                gm.QueueAchievement(ending.Key);
                MenuStyleUnlock.Unlock(ending.Key, forceChange: true);
            }
            var kind = (SaveSlotCompletionIcons.CompletionState) Enum.Parse(typeof(SaveSlotCompletionIcons.CompletionState), ending.Kind);
            pd.CompletedEndings |= kind;
            pd.LastCompletedEnding = kind;
            gm.ChangeToScene(ending.Scene, "door1", 0f);
            if (ending.BlackThread) gm.StartBlackThreadWorld();
            Debug.Log($"[BossRule] {ending.Scene} plays here: another game chose her ending");
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] {ending.Scene} did not play here: {e.GetBaseException().Message}");
        }
    }

    /// <summary>Whether the rides (keeps_hero: the Bellway's beast, the caravan) are followed (0.3.21).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // ride_follow's twin switches it off with a patch (it then reads false)
    public static bool FollowsRides() => true;

    /// <summary>Whether this game's hero is between rooms: its room change has not ended.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch (it then reads false)
    public static bool MidRoomChange() => HeroController.SilentInstance is { cState.transitioning: true };

    /// <summary>
    /// This game's cutscene reached the entry's release state with its hero still held, where nothing in this game gives
    /// it back: the Widow's talk (End) leaves the hero to her roar, which runs only in the game that runs her; a shrine
    /// followed past its End (a late or lost state) reaches Set Finished held. The hero takes input again here, unless
    /// it is changing room, respawning or dead.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static void Release(CutsceneEntry entry, string at) {
        if (HeroController.SilentInstance is not { acceptingInput: false } hero ||
            hero.cState.transitioning || hero.cState.hazardRespawning || hero.cState.dead) {
            var h = HeroController.SilentInstance;
            Debug.Log($"[BossRule] The cutscene {entry.Name} gives nothing back at {at}: " + (h == null
                ? "no hero"
                : $"accepting input {h.acceptingInput}, transitioning {h.cState.transitioning}, " +
                  $"respawning {h.cState.hazardRespawning}, dead {h.cState.dead}, locks {h.HeroLockState}"));
            return;
        }
        hero.StartAnimationControl();
        hero.RegainControl();
        Debug.Log($"[BossRule] The cutscene {entry.Name} gives the hero back at {at}");
    }

    /// <summary>
    /// (0.7.1 sounds B, NOTES 3227) The cutscene's own block on the hero's input goes with its end. A follow cuts a
    /// sub-script the FSM runs (RunFSM, the Flea Festival's Take Control), and one cut before its own unblock left this
    /// game's hero blocked until a quit, with acceptingInput true. Only this object's: an open inventory has its own.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // flea_festival's twin switches it off with a patch
    public static void Unblock(GameObject script) {
        if (HeroController.SilentInstance is { } hero) hero.RemoveInputBlocker(script);
    }

    /// <summary>The entry's FSMs on the object at its path in this room (CutsceneCatalog.IsAt), an active one first.</summary>
    private static List<PlayMakerFSM> Find(CutsceneEntry entry) {
        if (entry.OnCopy && !LooksOnCopies()) entry = entry with { OnCopy = false };
        var name = entry.Object.Substring(entry.Object.LastIndexOf('/') + 1);
        return RoomScan.All<PlayMakerFSM>(true)
            .Where(f => f.FsmName == entry.Fsm && f.gameObject.name == name && CutsceneCatalog.IsAt(entry, PathOf(f.transform)))
            .OrderByDescending(f => f.gameObject.activeInHierarchy)
            .ToList();
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
