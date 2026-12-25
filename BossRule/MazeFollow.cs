using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.5 World B, 5d) The game side of <see cref="MazeLayouts"/>: once this room's Mist Maze Controller is past its trap
/// picks, the scene host's game tells the room its layout (each picked set and the traps on in it); a game that is not
/// the scene host asks for it and takes it: the scene host's sets on, its own other picks off, and in each set the
/// scene host's traps on and the rest off. The Mite Traps are left to SSMP's entity copies.
/// (0.6 World B, Task 6c) Every ActivateRandomChildren in the room is followed too, by its path and its children's
/// places: the room's own Level Sets draw as the picks do (probe_maze_random: Dust_Maze_01's "Mist Maze Controller/Level
/// Set" Break L in one game, Safe (1) in the other), Dust_Maze_01's picks are Trap Sets, and two traps in one set can
/// share a name (Dust_Maze_06's Level Set (17)).
/// </summary>
internal static class MazeFollow {
    public const string Prefix = MazeLayouts.Prefix;
    // a following game asks this often, for this long after its own picks, until a layout comes
    private const float AskEvery = 0.5f;
    private const float AskFor = 5.0f;
    private const float LookEvery = 0.25f;  // the controller, till it is found: one that wakes late too

    /// <summary>Sends a room word to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game is its room's scene host; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private static string? _scene;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    private static PlayMakerFSM? _controller;
    private static readonly List<GameObject> Picks = new();  // this game's own picks, in pick order
    private static Dictionary<string, HashSet<string>>? _layout;  // the scene host's, until this game takes it
    private static bool _done;  // this game's controller is past its picks
    private static bool _told;
    private static float _doneAt;
    private static float _nextAsk;
    private static float _nextLook;

    /// <summary>Every frame: this room's maze controller; the scene host's game tells its layout once, a following
    /// game asks for it and takes it.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            _controller = null;
            _layout = null;
            _done = _told = false;
            _nextLook = 0f;
            if (Picks.Count > 0 && Picks[0] == null) Picks.Clear();  // last room's picks, gone with it
            return;
        }

        if (scene == null || !MazeLayouts.Maze(scene) || !Follows()) return;
        if (_controller == null) {
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + LookEvery;
            _controller = MazeController();
            if (_controller == null) return;
        }

        if (!_done) {
            if (!MazeLayouts.PicksDone(_controller.ActiveStateName)) return;
            _done = true;
            _doneAt = Time.unscaledTime;
            _nextAsk = 0f;
        }

        if (SceneHost?.Invoke() == true) {
            if (!_told) Tell(scene);
            return;
        }

        if (_layout != null) {
            Take(scene, _layout);
            _layout = null;
            _nextAsk = float.PositiveInfinity;  // taken: no more asks in this room
            return;
        }

        if (Time.unscaledTime >= _nextAsk && Time.unscaledTime <= _doneAt + AskFor) {
            _nextAsk = Time.unscaledTime + AskEvery;
            Send?.Invoke(scene, Prefix + MazeLayouts.Ask);
        }
    }

    /// <summary>A layout or an ask from another game in this room.</summary>
    public static void Echo(string word) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene == null || !Follows()) return;
        if (word == MazeLayouts.Ask) {
            if (SceneHost?.Invoke() == true && _done) Tell(scene);  // a game that came in later asks again
            return;
        }

        if (SceneHost?.Invoke() == true || MazeLayouts.Parse(word) is not { } layout) return;
        _layout = layout;  // taken on the next Tick once this game's own picks are done (Tick then stops asking)
    }

    private static void Tell(string scene) {
        _told = true;
        var randoms = UnityEngine.Object.FindObjectsByType<ActivateRandomChildren>(FindObjectsSortMode.None)
            .Where(r => r.gameObject.scene.name == scene && r.gameObject.activeInHierarchy)
            .Select(r => (MazeLayouts.RandomKey(PathOf(r.transform)), (IEnumerable<string>) Places(r.transform)
                .Where(c => c.Child.activeSelf).Select(c => c.Place.ToString()).ToList()));
        var word = MazeLayouts.Word(Picks.Where(p => p != null)
            .Select(p => (p.name, (IEnumerable<string>) Array.Empty<string>())).Concat(randoms));
        Send?.Invoke(scene, Prefix + word);
        Debug.Log($"[BossRule] Maze follow: told the room this game's layout {word} ({scene})");
    }

    private static void Take(string scene, Dictionary<string, HashSet<string>> layout) {
        var sets = _controller != null ? _controller.transform.Find(MazeLayouts.Sets) : null;
        // every candidate: this game's own picks (moved to the scene's root) and the sets still under Trap Sets
        var candidates = Picks.Where(p => p != null).ToList();
        if (sets != null) candidates.AddRange(Children(sets));
        foreach (var pick in candidates.Distinct()) {
            var on = MazeLayouts.Wants(layout, pick.name);
            if (pick.activeSelf != on) pick.SetActive(on);  // a set's ActivateRandomChildren draws again here...
            if (!on) continue;
            // to the scene's root as the controller's own SetParent moves a pick, so its traps' paths are the scene
            // host's (TrapFollow names a trap by its path)
            if (pick.transform.parent != null) pick.transform.parent = null;
        }

        foreach (var (path, on) in MazeLayouts.Randoms(layout)) {  // ...and every random's children are set after
            var random = GameObject.Find("/" + path);  // from the scene's root; a maze room loads alone
            if (random == null) continue;
            foreach (var (child, place) in Places(random.transform)) {
                var want = on.Contains(place);
                if (child.activeSelf != want) child.SetActive(want);
            }
        }

        Debug.Log($"[BossRule] Maze follow: took the scene host's layout {MazeLayouts.Word(layout.Select(kv => (kv.Key, (IEnumerable<string>) kv.Value)))} " +
                  $"over this game's {string.Join(",", Picks.Where(p => p != null).Select(p => p.name))} ({scene})");
    }

    /// <summary>A transform's children that this follow switches (not the Mite Traps, SSMP's).</summary>
    private static IEnumerable<GameObject> Children(Transform t) {
        foreach (Transform c in t) {
            if (!MazeLayouts.Kept(c.name)) yield return c.gameObject;
        }
    }

    /// <summary>A transform's children that this follow switches, each with its place among all its children.</summary>
    private static IEnumerable<(GameObject Child, int Place)> Places(Transform t) {
        for (var i = 0; i < t.childCount; i++) {
            var c = t.GetChild(i);
            if (!MazeLayouts.Kept(c.name)) yield return (c.gameObject, i);
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    private static PlayMakerFSM? MazeController() {
        foreach (var fsm in RoomScan.All<PlayMakerFSM>()) {
            if (fsm.FsmName == MazeLayouts.Fsm) return fsm;
        }

        return null;
    }

    /// <summary>Harmony postfix on GetRandomChildSceneSeed.OnEnter: the maze controller's picks from its Trap Sets, kept
    /// in this game (the layout's own part). Set Silkflies' picks come from another child and are left out.</summary>
    public static void PickPostfix(GetRandomChildSceneSeed __instance) {
        if (__instance.Fsm?.Name != MazeLayouts.Fsm || __instance.StoreResult?.Value is not { } pick) return;
        if (pick.transform.parent == null || pick.transform.parent.name != MazeLayouts.Sets) return;
        var scene = pick.scene.name;
        if (scene != _scene) {  // the room's first pick can come before this room's first Tick
            _scene = scene;
            _controller = null;
            _layout = null;
            _done = _told = false;
            _nextLook = 0f;
        }

        if (Picks.Count > 0 && Picks[0] == null) Picks.Clear();  // last visit's picks, gone with their room
        Picks.Add(pick);
    }

    /// <summary>Whether the follow is on. Not inlined: a check's twin skips it (CoopQA skip; the method returns false),
    /// so each game keeps its own layout.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
