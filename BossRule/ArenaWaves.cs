using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (coop) An ordinary wave arena (a BattleScene in a room the boss catalog does not list) starts and moves on to each wave
/// in every game in its room as it does in the game that runs the room. Each game ran its own: in a game that does not
/// run the room the arena started only as its own hero walked in, so with the friend outside or late its gates never
/// shut there, and its waves counted SSMP's hidden originals of the enemies, so they stopped (Bone_01's waves 3 and 4,
/// Dock_08's 6 and 7, Room_Forge's 5, both ways round; the Act 1 sweep's arena rows, 0.3.21 Part C). The scene host's
/// game sends each arena's start and each wave as it starts (and the wave it is on every second while it runs, for a
/// player who comes into the room later); a following game starts its own arena (its gates shut, its music) and each
/// wave the host's reached, and its own count no longer moves its waves on. Its end stays ArenaWins'.
/// </summary>
internal static class ArenaWaves {
    /// <summary>A follow message's state that is an arena's wave: "Arena Wave: ", the arena's path, "|", the wave.</summary>
    public const string Prefix = "Arena Wave: ";

    private static readonly MethodInfo StartWave = AccessTools.Method(typeof(BattleScene), "StartWave");

    /// <summary>The scene host's wave of each arena in this room (a following game).</summary>
    private static readonly Dictionary<string, int> HostWave = new();

    /// <summary>When this game first heard of each of those arenas (ArenaWave.StartsLate).</summary>
    private static readonly Dictionary<string, float> HostSince = new();

    /// <summary>StartGate.InFight; set by the client add-on.</summary>
    public static Func<BattleScene, bool>? InFight;

    /// <summary>The last wave this game started for each arena, its start being wave 0 (a following game).</summary>
    private static readonly Dictionary<string, int> Kicked = new();

    /// <summary>The waves this game started while it followed the room (their BATTLE START reached no live enemy).</summary>
    private static readonly HashSet<BattleWave> StartedFollowing = new();

    /// <summary>When each wave last started in this game, whoever ran the room (ArenaWave.CountsNow).</summary>
    private static readonly Dictionary<BattleWave, float> WaveStartedAt = new();

    /// <summary>The wave children's FSMs given their BATTLE START again since the takeover.</summary>
    private static readonly HashSet<PlayMakerFSM> WokenAgain = new();

    /// <summary>An arena's waves' children as it woke with its room, before any wave ran (ArenaLeft).</summary>
    private class Noted {
        public BattleScene Battle = null!;
        public string Path = "";
        public Transform[][] Children = null!;
        public HealthManager?[][] Health = null!;
        public string[][] Names = null!;
        /// <summary>The children with health 0 from the start: a hammock with a pirate in it (ArenaWave.Holds).</summary>
        public HashSet<Transform> Scenery = null!;
        /// <summary>The list last sent, as a hash: 0 is none.</summary>
        public int Sent;
    }

    private static readonly List<Noted> Notes = [];

    /// <summary>Each arena's children that left its waves unfought in the scene host's game (a following game).</summary>
    private static readonly Dictionary<string, List<ArenaLeft.Entry>> HostLeft = new();

    /// <summary>The children the runner's list took out of their waves at this game's takeover (WakeLost).</summary>
    private static readonly List<(BattleWave Wave, Transform Child)> LetOut = [];

    /// <summary>Until when the takeover's wave children are looked at (WakeLost).</summary>
    private static float _wakeUntil = -1f;

    private static string? _room;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;


    /// <summary>The room's boss was beaten (StartGate.EndFollowed): no arena of it starts here any more.</summary>
    private static bool _won;

    /// <summary>This game followed the room's arenas (it did not run the room) since it came into it.</summary>
    private static bool _followed;

    /// <summary>This game took the room's arenas over from the game that ran them.</summary>
    private static bool _tookOver;

    /// <summary>Children are being taken out of their waves: a wave left with none has the arena count at once, for each
    /// wave again, and each count would start the next wave once more. One count comes after them all.</summary>
    private static bool _taking;
    private static float _nextSend, _nextLook;

    /// <summary>
    /// Prefix on <c>BattleScene.StartBattle</c>: the scene host's game sends the arena's start (wave 0), unless an earlier
    /// prefix held it (ArenaHold: an ordinary arena waits up to WaitRule.RoomWaitS for every hero in its room; World B,
    /// 2026-11-20).
    /// </summary>
    public static void StartBattlePrefix(BattleScene __instance, bool __runOriginal) {
        if (__runOriginal) SendWave(__instance, 0);
    }

    /// <summary>Prefix on <c>BattleScene.Awake</c>: notes its waves' children, the same in every game: the room's own.</summary>
    public static void AwakePrefix(BattleScene __instance) {
        Notes.RemoveAll(n => n.Battle == null || n.Battle == __instance);
        var children = __instance.waves.Select(w => w == null ? [] : w.transform.Cast<Transform>().ToArray()).ToArray();
        Notes.Add(new Noted {
            Battle = __instance, Path = PathOf(__instance.transform), Children = children,
            Health = children.Select(w => w.Select(c => c.GetComponent<HealthManager>()).ToArray()).ToArray(),
            Names = children.Select(w => w.Select(c => c.name.Replace('|', '/')).ToArray()).ToArray(),
            Scenery = [.. children.SelectMany(w => w).Where(c => c.TryGetComponent<HealthManager>(out var hm) && hm.hp <= 0)]
        });
    }

    /// <summary>Prefix on <c>BattleScene.StartWave</c>: the scene host's game sends each wave as it starts.</summary>
    public static void StartWavePrefix(BattleScene __instance, int waveNumber) {
        // (0.3.21, print only: arena_waves' lag failure) what started each wave, in either game; StartWave is a
        // coroutine, so this runs as it is made, before its start delay sets currentWave
        var from = new System.Diagnostics.StackTrace(1, false).GetFrames()?.Skip(1).Take(5)
            .Select(f => f.GetMethod()?.Name).Where(n => n != null);
        Debug.Log($"[BossRule] Arena wave made: {PathOf(__instance.transform)} {waveNumber} (current {__instance.currentWave}, " +
                  $"from {string.Join(" < ", from ?? Enumerable.Empty<string?>())})");
        SendWave(__instance, waveNumber);
    }

    /// <summary>
    /// Prefix on <c>BattleScene.WaveEnd</c>: in a following game the arena's own count does not move its waves on (it
    /// counts SSMP's hidden originals); the scene host's waves do.
    /// </summary>
    public static bool WaveEndPrefix(BattleScene __instance) => !_taking && !Following(__instance);

    /// <summary>The scene host's arena at path in room started that wave: this game's follows at the next look.</summary>
    public static void Received(string room, string text) {
        if (ArenaWave.Parse(text) is not var (path, wave)) return;
        NewRoom(room);
        if (!HostSince.ContainsKey(path)) HostSince[path] = Time.unscaledTime;
        if (!HostWave.TryGetValue(path, out var had) || wave > had) HostWave[path] = wave;
        _nextLook = 0f;
    }

    /// <summary>The scene host's list of the children that left its arena's waves unfought: kept for this game's takeover.</summary>
    public static void ReceivedLeft(string room, string text) {
        if (ArenaLeft.Parse(text) is not var (path, left)) return;
        NewRoom(room);
        HostLeft[path] = left;
    }

    /// <summary>
    /// The scene host's game: each running arena's children that left its started waves unfought, sent as the list changes
    /// and with each second's wave (a player who comes into the room later). Started: here or, after a takeover, in the
    /// game that ran the room before.
    /// </summary>
    private static void SendLeft(string room, bool due) {
        foreach (var n in Notes) {
            if (n.Battle == null || !n.Battle.isActiveAndEnabled || !StartGate.BattleStarted(n.Battle) ||
                StartGate.BattleCompleted(n.Battle)) continue;
            var last = Math.Max(n.Battle.currentWave, HostWave.TryGetValue(n.Path, out var w) ? w : 0);
            var left = new List<ArenaLeft.Entry>();
            var sum = 0;
            for (var wave = 0; wave <= last && wave < n.Children.Length; wave++) {
                if (n.Battle.waves[wave] == null) continue;
                var parent = n.Battle.waves[wave].transform;
                for (var at = 0; at < n.Children[wave].Length; at++) {
                    var child = n.Children[wave][at];
                    // a destroyed child's HealthManager still holds its last hp: a killed one is told from one that left
                    var hm = n.Health[wave][at];
                    if (!ArenaLeft.Is(child != null && child.parent == parent, hm is null ? null : hm.hp)) continue;
                    left.Add(new ArenaLeft.Entry(wave, n.Children[wave].Length, at, n.Names[wave][at]));
                    sum = sum * 31 + wave * 1000 + at + 1;
                }
            }

            if (sum == n.Sent && !(due && left.Count > 0)) continue;
            if (sum != n.Sent) {
                Debug.Log($"[BossRule] Left their waves unfought in the arena {n.Path}: " +
                          $"({string.Join(", ", left.Select(e => $"wave {e.Wave} {e.Name}"))})");
            }

            n.Sent = sum;
            Send(room, ArenaLeft.Prefix + ArenaLeft.Message(n.Path, left));
        }
    }

    /// <summary>
    /// Once per frame: the scene host's game sends its running arenas' waves every second; a following game's arenas take
    /// their steps every 0.2 s.
    /// </summary>
    public static void Tick() {
        var room = GameManager.SilentInstance?.sceneName;
        NewRoom(room);
        var catalog = ArenaWins.CatalogRoom?.Invoke(room ?? "") != false;
        // an unset CatalogRoom (no add-on wiring) skips every room, as before (World B's read)
        if (room == null || ArenaWins.CatalogRoom == null || !ArenaWave.Followed(catalog, FollowsCatalog())) return;
        var sceneHost = ArenaWins.SceneHost?.Invoke() == true;
        if (!catalog && ArenaWave.TakesOver(_followed, sceneHost)) {  // a catalog room's takeover stays StartGate's
            _followed = false;
            _tookOver = true;
            LetOut.Clear();
            ClearGone();
            _wakeUntil = Time.unscaledTime + WakeS;
            WokenAgain.Clear();
        } else if (ArenaWins.NotSceneHost?.Invoke() == true) {
            _followed = true;
        }

        if (sceneHost && Time.unscaledTime < _wakeUntil) WakeLost();

        if (sceneHost && !catalog) SendLeft(room, Time.unscaledTime >= _nextSend);
        if (sceneHost && Time.unscaledTime >= _nextSend) {
            _nextSend = Time.unscaledTime + 1f;
            foreach (var battle in RoomScan.Shared<BattleScene>(inactive: true)) {
                if (battle.isActiveAndEnabled && StartGate.BattleStarted(battle) && !StartGate.BattleCompleted(battle)) {
                    SendWave(battle, battle.currentWave);
                    SendPieces(room, battle);
                    // (0.7.3) a hammock whose pirate jumped out after the takeover, not knowing which hammock was its own
                    if (_tookOver && CountsNow(battle) && TakeGone(battle, true) is { Count: > 0 } emptied) {
                        Debug.Log($"[BossRule] Out of the waves of {PathOf(battle.transform)}, empty now: {string.Join(", ", emptied)}");
                        battle.CheckEnemies();
                    }
                }
            }
        }

        if (ArenaWins.NotSceneHost?.Invoke() != true || Time.unscaledTime < _nextLook || !Follows()) return;
        _nextLook = Time.unscaledTime + 0.2f;
        foreach (var battle in RoomScan.Shared<BattleScene>(inactive: true)) {
            var path = PathOf(battle.transform);
            if (!battle.isActiveAndEnabled || !HostWave.TryGetValue(path, out var hostWave)) continue;
            if (StartsRooms()) StartRoom(battle, hostWave);
            var started = StartGate.BattleStarted(battle);
            var kicked = Math.Max(Kicked.TryGetValue(path, out var k) ? k : -1, started ? battle.currentWave : -1);
            var step = ArenaWave.For(started, StartGate.BattleCompleted(battle), kicked, hostWave);
            var late = catalog && step == WaveStep.Start && StartsLate() &&
                       ArenaWave.StartsLate(InFight?.Invoke(battle) == true, _won, Time.unscaledTime - HostSince[path]);
            step = ArenaWave.InRoom(catalog, step, late);
            if (step == WaveStep.Start) {
                Kicked[path] = 0;
                battle.StartBattle();
            } else if (step == WaveStep.Wave) {
                Kicked[path] = kicked + 1;
                battle.StartCoroutine((IEnumerator) StartWave.Invoke(battle, [kicked + 1]));
            }

            if (step != WaveStep.None) Debug.Log($"[BossRule] The arena {path} follows the room's: {step} {Kicked[path]}");
        }
    }

    /// <summary>
    /// The switch the twin turns off (a skipped bool method returns false): a following game's arena runs on its own, as
    /// before 0.3.21.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    /// <summary>saviour_camera+late's switch: off, a player back in a boss's arena fight finds its gates open.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartsLate() => true;

    /// <summary>The room's fight was won: no arena starts here late.</summary>
    public static void Won(string room) {
        if (room == _room) _won = true;
    }

    /// <summary>Whether this game started that arena for the scene host's; it may still be in its start pause.</summary>
    public static bool Started(BattleScene battle) => Kicked.ContainsKey(PathOf(battle.transform));

    /// <summary>(0.7.1 sounds A, S25) A following arena's room FSMs that wait for its start get it (ArenaWave.StartsRoom):
    /// the boss sends it up from the game that runs it only. Of 546 rooms, the Summoned Saviour's alone has one. Its talk
    /// leaves the hero held for his roar to free; a player who came back into the fight gets no roar, so it is freed here.</summary>
    private static void StartRoom(BattleScene battle, int hostWave) {
        if (battle.transform.parent is not { } above) return;
        foreach (var fsm in above.GetComponentsInParent<PlayMakerFSM>()) {
            if (fsm.Fsm?.ActiveState is not { } state ||
                !ArenaWave.StartsRoom(hostWave, state.Transitions.Select(t => t.EventName))) continue;
            Debug.Log($"[BossRule] The room's {fsm.name} {fsm.FsmName} starts with the scene host's arena, in {state.Name}");
            fsm.SendEvent(ArenaWave.BattleStart);
            StartGate.Release("the fight is on and this player's talk is over");
        }
    }

    /// <summary>Not inlined: S25's twin skips it, which gives false (the other player's camera stays held).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartsRooms() => true;

    /// <summary>
    /// (0.5 enemies A, 5c A) The switch the twin turns off: a catalog room's arenas are not followed, as before (the
    /// friend's Swamp Shaman arena stops at its third wave).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsCatalog() => true;

    /// <summary>
    /// The forced twin's switch (Ant_05b's lead rejoin): off, an arena taken over keeps the originals of the enemies the
    /// room's runner killed in its waves, and never ends.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ClearsGone() => true;

    /// <summary>
    /// (Ant_05b's lead rejoin; the project's ruling, 2026-11-20) This game has just taken the room over from the
    /// game that ran it (its player quit). While it followed, the enemies the runner killed died here only as SSMP's
    /// copies: their originals, hp 0 (SSMP sets it at the copy's death) and switched off at the takeover, stay children
    /// of their waves, and an arena counts its waves' children to end a wave (BattleScene.DoCheckEnemiesNew). So with the
    /// runner gone mid-wave, the wave never ended and its players stayed shut in (the old build too, held to wave 1: 3 of
    /// 3, b-w1-old-*-p4.log). Each such original leaves its wave, as a death in the game destroys the enemy, and each
    /// running arena counts again. (0.7, NOTES 2609) So does each the runner told had left its wave unfought (ArenaLeft):
    /// only its parent goes, so one let out alive fights on. (0.7.2) And an arena with none to take out counts again too: a
    /// wave this game had done itself while it followed (WaveEndPrefix let nothing end it) stayed on for good, its gates
    /// shut, where the enemies have no copy (Sea of Sorrow's pirates).
    /// </summary>
    private static void ClearGone() {
        if (!ClearsGone()) return;
        foreach (var battle in Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)) {
            if (!battle.isActiveAndEnabled || !StartGate.BattleStarted(battle) || StartGate.BattleCompleted(battle)) continue;
            var gone = TakeGone(battle, false);
            var kills = string.Join(", ", gone);
            var told = TakeLeft(battle, gone);
            Debug.Log($"[BossRule] Took over the arena {PathOf(battle.transform)} at wave {battle.currentWave}: the runner's " +
                      $"kills out of its waves ({kills}); left unfought there, out of them too ({told})");
            if ((gone.Count > 0 || CountsAlways()) && CountsNow(battle)) battle.CheckEnemies();
        }
    }

    /// <summary>The arena's killed children out of its waves, or only its emptied scenery (ArenaWave.Holds); their names.</summary>
    private static List<string> TakeGone(BattleScene battle, bool sceneryOnly) {
        var gone = new List<string>();
        _taking = true;
        try {
            foreach (var wave in battle.waves.Where(w => w != null)) {
                foreach (var child in wave.transform.Cast<Transform>().ToList()) {
                    var hm = child.GetComponent<HealthManager>();
                    if (sceneryOnly && !IsScenery(child) || !ArenaWave.Gone(hm != null ? hm.hp : null) || Holds(child)) continue;
                    child.SetParent(null, true);
                    gone.Add(child.name);
                }
            }
        } finally {
            _taking = false;
        }

        return gone;
    }

    private static bool IsScenery(Transform child) => Notes.Any(n => n.Scenery.Contains(child));

    private static bool Holds(Transform child) => ArenaWave.Holds(IsScenery(child) ? 0 : null,
        child.GetComponentsInChildren<HealthManager>(true).Where(h => h.transform != child).Select(h => h.hp));

    /// <summary>Whether the arena's latest wave here has had the game's own count (ArenaWave.CountsNow).</summary>
    private static bool CountsNow(BattleScene battle) {
        var latest = Math.Max(Kicked.TryGetValue(PathOf(battle.transform), out var k) ? k : 0, battle.currentWave);
        var wave = battle.waves.ElementAtOrDefault(latest);
        return ArenaWave.CountsNow(wave != null && WaveStartedAt.TryGetValue(wave, out var at) ? at : null, Time.time - Time.deltaTime);
    }

    /// <summary>takeover_wave_done's switch (NOTES 3540): off, only an arena whose enemies the runner killed counts again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CountsAlways() => true;

    /// <summary>The runner's list's originals out of their waves here, added to gone; returns them for the log.</summary>
    private static string TakeLeft(BattleScene battle, List<string> gone) {
        var note = Notes.FirstOrDefault(n => n.Battle == battle);
        if (!TakesLeft() || note == null || !HostLeft.TryGetValue(note.Path, out var left)) return "";
        var (take, differ) = ArenaLeft.Takes(note.Names, left);
        var told = new List<string>();
        foreach (var e in take) {
            var child = note.Children[e.Wave][e.At];
            if (child == null || battle.waves[e.Wave] == null || child.parent != battle.waves[e.Wave].transform) continue;
            _taking = true;
            try {
                child.SetParent(null, true);
            } finally {
                _taking = false;
            }

            LetOut.Add((battle.waves[e.Wave], child));
            told.Add($"wave {e.Wave} {e.Name}");
        }

        gone.AddRange(told);
        told.AddRange(differ.Select(w => $"wave {w} left whole: {note.Names.ElementAtOrDefault(w)?.Length ?? 0} noted here, " +
                                         $"{left.First(e => e.Wave == w).Count} there"));
        return string.Join(", ", told);
    }

    /// <summary>arena_takeover+left's switch: off, a child that left unfought in the runner's game stays in its wave here.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool TakesLeft() => true;

    /// <summary>
    /// Postfix on <c>BattleWave.WaveStarted</c>: a wave started while this game follows the room is kept (WakeLost). Its
    /// BATTLE START went to SSMP's originals, switched off here, and was lost.
    /// </summary>
    public static void WaveStartedPostfix(BattleWave __instance) {
        WaveStartedAt[__instance] = Time.time;
        if (ArenaWins.NotSceneHost?.Invoke() != true) return;
        StartedFollowing.Add(__instance);
        Debug.Log($"[BossRule] A wave started while following: {PathOf(__instance.transform)}");
    }

    /// <summary>How long after the takeover a wave child that comes into its waiting state still gets its start (its
    /// original's FSM may start from its first state as it is switched on: Init Pause waits a frame).</summary>
    private const float WakeS = 1f;

    /// <summary>
    /// The switch the twin turns off (a skipped bool method returns false): a taken-over wave's children that lost their
    /// start stay waiting.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WakesLostStarts() => true;

    /// <summary>
    /// (Dock_08's lead rejoin, 0.4) The room's runner quit in its arena's first wave's start delay, before its own start
    /// woke the wave's Dock Worker; this game, still following, started that wave itself and its BATTLE START went to
    /// SSMP's switched-off original, so after the takeover the Dock Worker stayed in Battle Dormant (no renderer, no hurt
    /// box) and its wave never ended (World B's arena pass; probe_wave_takeover: BATTLE START sent by hand woke it). Each
    /// FSM of a child of a wave started while following whose state still waits for BATTLE START gets it, once, as
    /// BattleWave.WaveStarted sends it.
    /// </summary>
    private static void WakeLost() {
        if (!WakesLostStarts()) return;
        foreach (var wave in StartedFollowing) {
            if (wave == null) continue;
            // (0.7) and one let out of it by the runner's list but still there: Ant_05b's scout, its leave not yet over
            var letOut = LetOut.Where(l => l.Wave == wave && l.Child != null && l.Child.gameObject.activeInHierarchy).Select(l => l.Child);
            foreach (var child in wave.transform.Cast<Transform>().Concat(letOut).ToList()) {
                // (0.7.3) and the pirate in a hammock, which passed the start on to SSMP's switched-off original
                foreach (var fsm in Holds(child) ? child.GetComponentsInChildren<PlayMakerFSM>() : child.GetComponents<PlayMakerFSM>()) {
                    var events = fsm.Fsm.ActiveState?.Transitions.Select(t => t.EventName) ?? Enumerable.Empty<string>();
                    if (WokenAgain.Contains(fsm) || !ArenaWave.WakesAgain(true, events)) continue;
                    WokenAgain.Add(fsm);
                    var was = fsm.ActiveStateName;
                    fsm.SendEvent(ArenaWave.BattleStart);
                    Debug.Log($"[BossRule] Took over the wave {PathOf(wave.transform)}: its BATTLE START sent again to " +
                              $"{child.name} {fsm.FsmName} (in {was}, now {fsm.ActiveStateName}; lost while following)");
                }
            }
        }
    }

    /// <summary>
    /// (0.7 looks, the Slab Key) Before the scene host's win ends this following game's arena (ArenaWins.EndHere): each
    /// wave the host's reached that this one has not started yet starts first (ArenaWave.AtEnd), as the host's did. The
    /// win and a last wave that ends at once arrive together, and the win's step came first.
    /// </summary>
    public static void CatchUp(BattleScene battle) {
        if (!CatchesUp() || !Following(battle)) return;
        var path = PathOf(battle.transform);
        var started = StartGate.BattleStarted(battle);
        var kicked = Math.Max(Kicked.TryGetValue(path, out var k) ? k : -1, started ? battle.currentWave : -1);
        var behind = ArenaWave.AtEnd(started, kicked, HostWave[path]);
        foreach (var wave in behind) battle.StartCoroutine((IEnumerator) StartWave.Invoke(battle, [wave]));
        if (behind.Length == 0) return;
        Kicked[path] = behind[^1];
        Debug.Log($"[BossRule] The arena {path} starts the host's waves {string.Join(", ", behind)} before its win here");
    }

    /// <summary>The switch slab_key's twin turns off (a skipped bool method returns false): the win ends it first.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CatchesUp() => true;

    private static bool Following(BattleScene battle) {
        var room = GameManager.SilentInstance?.sceneName;
        return room != null && ArenaWins.NotSceneHost?.Invoke() == true && ArenaWins.CatalogRoom != null &&
               ArenaWave.Followed(ArenaWins.CatalogRoom?.Invoke(room) != false, FollowsCatalog()) &&
               Follows() && HostWave.ContainsKey(PathOf(battle.transform));
    }

    /// <summary>
    /// (0.7.1, NOTES 3208) The switch arena_breaks' twins turn off (a skipped bool method returns false): a game that comes in
    /// after an enemy broke a piece of the arena keeps it whole.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool BreaksLate() => true;

    /// <summary>The scene host's game: with each second's wave, the arena's pieces an enemy has broken.</summary>
    private static void SendPieces(string room, BattleScene battle) {
        foreach (var piece in ArenaPiecesRule.Of(room)) {
            if (PieceFsm(battle, piece) is { } fsm && piece.Broken(fsm.gameObject.activeSelf, fsm.ActiveStateName)) Send(room, ArenaPiecesRule.Prefix + piece.Path);
        }
    }

    /// <summary>A piece the scene host's game has broken: this game's, still whole, gives way at once, with none
    /// of the shaking before it: a late player could be on it by then.</summary>
    public static void ReceivedPiece(string room, string path) {
        if (room != GameManager.SilentInstance?.sceneName || ArenaWins.NotSceneHost?.Invoke() != true || !BreaksLate()) return;
        foreach (var piece in ArenaPiecesRule.Of(room)) {
            if (piece.Path != path) continue;
            foreach (var battle in Object.FindObjectsByType<BattleScene>(FindObjectsSortMode.None)) {
                if (PieceFsm(battle, piece) is not { } fsm || fsm.ActiveStateName != ArenaPiecesRule.Whole || !fsm.gameObject.activeSelf) continue;
                Debug.Log($"[BossRule] The arena's {path} broke before this game came in: it breaks here too");
                fsm.SetState(piece.Gone);
            }
        }
    }

    /// <summary>
    /// (0.7.1, NOTES 3241) The switch arena_breaks+start's twin turns off (a skipped bool method returns false): the walls an
    /// arena's start script breaks go in the starter's game only, and stay solid for the other player.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool BreaksAtStart() => true;

    /// <summary>An ordinary arena starts here, by this game's own hero, with the room's or as this player comes in during
    /// the fight: the pieces its start script breaks, still whole where that script did not run, give way.</summary>
    public static void BreakAtStart(string room, BattleScene battle) {
        foreach (var piece in ArenaPiecesRule.AtStart(room)) {
            if (PieceFsm(battle, piece) is not { } fsm || fsm.ActiveStateName != ArenaPiecesRule.Whole || !BreaksAtStart()) continue;
            Debug.Log($"[BossRule] The arena's {piece.Path} breaks with its start here");
            fsm.SetState(piece.Gone);
        }

        // (0.7.2, NOTES 3241) Ant_08's script also shuts the cellar's trapdoor, and opens it once the reward is taken. Its
        // press spot goes off first, as the skipped states do: a press during the fight would never be answered. Only for a
        // hero already down in the cellar: the trapdoor lies right under the way in, and shut as a player came in it threw
        // them back out
        if (ArenaPiecesRule.StartScript(room) is not { } script || battle.transform.Find(script.Path) is not { } at ||
            at.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == script.Fsm) is not { } start ||
            start.ActiveStateName != script.Waits || !at.TryGetComponent<InteractableBase>(out var press) ||
            InteractManager.BlockingInteractable == press ||
            start.FsmVariables.GetFsmGameObject("Trapdoor")?.Value is not { } trapdoor || HeroController.SilentInstance is not { } hero ||
            hero.transitionState != GlobalEnums.HeroTransitionState.WAITING_TO_TRANSITION ||
            hero.transform.position.y > trapdoor.transform.position.y - 2f || !BreaksAtStart()) return;
        Debug.Log($"[BossRule] The arena's {script.Path} starts here as in the starter's game");
        press.Deactivate(false);
        start.FsmVariables.GetFsmGameObject("Ant Regions")?.Value?.SetActive(true);
        start.SetState(script.Starts);
    }

    private static PlayMakerFSM? PieceFsm(BattleScene battle, ArenaPiecesRule.Piece piece) {
        var at = battle.transform.Find(piece.Path);
        return at == null ? null : at.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == piece.Fsm);
    }

    private static void SendWave(BattleScene battle, int wave) {
        var room = GameManager.SilentInstance?.sceneName;
        if (room == null || ArenaWins.SceneHost?.Invoke() != true || ArenaWins.CatalogRoom == null ||
            !ArenaWave.Followed(ArenaWins.CatalogRoom?.Invoke(room) != false, FollowsCatalog())) return;
        Send(room, Prefix + ArenaWave.Message(PathOf(battle.transform), wave));
    }

    private static void Send(string room, string state) {
        try {
            ArenaWins.Send?.Invoke(room, state);
        } catch (InvalidOperationException e) {
            // SSMP's connection closed before its disconnect reached this frame (as ArenaWins)
            Debug.Log($"[BossRule] An arena's state was not sent: {e.Message}");
        }
    }

    private static void NewRoom(string? room) {
        if (room == _room) return;
        _room = room;
        _followed = false;
        _tookOver = false;
        _won = false;
        HostWave.Clear();
        HostSince.Clear();
        HostLeft.Clear();
        Kicked.Clear();
        StartedFollowing.Clear();
        WaveStartedAt.Clear();
        LetOut.Clear();
        WokenAgain.Clear();
        _wakeUntil = -1f;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
