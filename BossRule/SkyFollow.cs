using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3) The game side of <see cref="SkyPicks"/>: a game that draws tells the room each child its timers turn on, and
/// every other game there turns on the same; a game that does not draw has its timers held (their own Disable). The
/// fishing game's sets are drawn once, as the room loads: a game that is not the scene host asks for the scene host's
/// and takes them.
/// </summary>
internal static class SkyFollow {
    private const float LookEvery = 0.5f, LookFor = 3f, AskFor = 5f;

    /// <summary>Sends a room word to the room's other players, unlogged; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game is its room's scene host; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private sealed class Timer(ActivateRandomChildrenTimer on, float radius, float longest) {
        public readonly ActivateRandomChildrenTimer On = on;
        public readonly float Radius = radius, Longest = longest;
        public readonly HashSet<int> Lit = new();  // its children on at the last look
        public float NearAt = Time.time;  // another game's last draw in reach; at first this game waits a round for one
        public bool Held;
    }

    private static readonly Dictionary<string, Timer> Timers = new();
    private static string? _scene;
    private static float _sceneAt, _nextLook;
    private static bool _taken;  // the scene host's sets

    /// <summary>This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    /// <summary>Every frame, out of a session too: then every timer held is let go.</summary>
    public static void Tick(bool connected) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            Timers.Clear();
            _sceneAt = Time.unscaledTime;
            _nextLook = 0f;
            _taken = false;
            return;
        }

        if (scene == null || !scene.StartsWith("Bay_", StringComparison.Ordinal)) return;
        var follows = connected && Follows();
        var host = SceneHost?.Invoke() == true;
        if (follows && Time.unscaledTime >= _nextLook && Time.unscaledTime < _sceneAt + AskFor) {
            _nextLook = Time.unscaledTime + LookEvery;
            if (Time.unscaledTime < _sceneAt + LookFor) Look(scene);
            if (scene == SkyPicks.SetsRoom && !host && !_taken) Send?.Invoke(scene, SkyPicks.Prefix + SkyPicks.Ask);
        }

        foreach (var (path, timer) in Timers) {
            if (timer.On == null) continue;
            var draws = !follows || SkyPicks.Draws(host, timer.Radius, Time.time - timer.NearAt, timer.Longest);
            if (timer.Held == draws) {
                timer.Held = !draws;
                if (draws) timer.On.Enable(); else timer.On.Disable();
            }

            var lit = Lit(timer.On.transform);
            if (follows && draws) {
                var fresh = lit.Where(i => !timer.Lit.Contains(i)).ToList();
                if (fresh.Count > 0) Send?.Invoke(scene, SkyPicks.Prefix + SkyPicks.Word(path, fresh));
            }

            timer.Lit.Clear();
            timer.Lit.UnionWith(lit);
        }
    }

    /// <summary>Another game's draw, or its ask for the sets.</summary>
    public static void Echo(string word) {
        if (GameManager.SilentInstance?.sceneName is not { } scene || scene != _scene || !Follows()) return;
        var host = SceneHost?.Invoke() == true;
        if (word == SkyPicks.Ask) {
            if (!host) return;
            foreach (var name in SkyPicks.Sets) {
                if (GameObject.Find("/" + name) is { } mine) Send?.Invoke(scene, SkyPicks.Prefix + SkyPicks.Word(name, Lit(mine.transform)));
            }

            return;
        }

        if (SkyPicks.Parse(word) is not var (path, on)) return;
        if (SkyPicks.Sets.Contains(path)) {
            if (host || GameObject.Find("/" + path) is not { } set) return;
            _taken = true;
            for (var i = 0; i < set.transform.childCount; i++) {
                var child = set.transform.GetChild(i).gameObject;
                if (child.activeSelf != on.Contains(i)) child.SetActive(on.Contains(i));
            }

            Debug.Log($"[BossRule] Sky taken: {word} ({scene})");
            return;
        }

        if (!Timers.TryGetValue(path, out var timer) || timer.On == null) return;
        var hero = HeroController.SilentInstance?.transform.position ?? Vector3.zero;
        foreach (var i in on.Where(i => i < timer.On.transform.childCount)) {
            var child = timer.On.transform.GetChild(i);
            if (Vector2.Distance(child.position, hero) <= timer.Radius) timer.NearAt = Time.time;
            timer.Lit.Add(i);  // so it is not told back
            child.gameObject.SetActive(true);
        }
    }

    private static List<int> Lit(Transform t) => Enumerable.Range(0, t.childCount).Where(i => t.GetChild(i).gameObject.activeSelf).ToList();

    private static void Look(string scene) {
        foreach (var timer in RoomScan.All<ActivateRandomChildrenTimer>(inactive: true)) {
            var path = PathOf(timer.transform);
            if (!SkyPicks.Follows(scene, timer.gameObject.name) || Timers.ContainsKey(path)) continue;
            var own = Traverse.Create(timer);
            Timers[path] = new Timer(timer, own.Field<float>("heroRadius").Value, own.Field<TeamCherry.SharedUtils.MinMaxFloat>("delayBetween").Value.End);
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    /// <summary>Whether the follow is on. Not inlined: a check's twin skips it (CoopQA skip; the method returns false),
    /// so each game keeps its own sky.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
