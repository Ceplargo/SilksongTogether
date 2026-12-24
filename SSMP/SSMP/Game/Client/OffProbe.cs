using System.Collections.Generic;
using System.Text;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 hits, print only, NOTES 1823) Page y's Moorwing: in the copy's game his hurt box and idle particles never
/// showed all fight, though SSMP switched the hurt box on. When SSMP switches an object on (or plays its particles) and
/// it is off in the hierarchy then or within <see cref="WatchS"/>, this logs the nearest object that is off, who last
/// switched that one and when, and the original's same object. Every ActivateGameObject a game runs is recorded, and
/// each object that was off when SSMP made a copy. Off unless CoopQA's offprobe command starts it: until then no hook
/// is installed and the call sites build nothing (<see cref="On"/>).
/// </summary>
internal static class OffProbe {
    /// <summary>How long after a switch-on an object is watched.</summary>
    private const float WatchS = 1f;

    /// <summary>Recorded switches held at most, then dropped (print only).</summary>
    private const int MaxRecorded = 50000;

    private static readonly Dictionary<int, (bool On, string Who, float At, int Frame)> Last = new();
    private static readonly List<(GameObject Go, string Who, float From, float Until)> Watched = [];
    private static bool _ticking;

    private static Hook? _enter;
    private static Hook? _exit;

    /// <summary>Whether the probe records and reports (CoopQA's offprobe start).</summary>
    public static bool On { get; private set; }

    /// <summary>Whether ActivateGameObject's hooks are installed (CoopQA's offprobe status).</summary>
    public static bool Hooked => _enter != null || _exit != null;

    /// <summary>Installs ActivateGameObject's hooks and starts recording (CoopQA's offprobe start).</summary>
    public static void Start() {
        On = true;
        if (Hooked) return;
        try {
            _enter = new Hook(typeof(ActivateGameObject).GetMethod(nameof(ActivateGameObject.OnEnter))!, OnEnter);
            _exit = new Hook(typeof(ActivateGameObject).GetMethod(nameof(ActivateGameObject.OnExit))!, OnExit);
        } catch (System.Exception e) {
            Logger.Error($"(coop) off probe: could not hook ActivateGameObject:\n{e}");
        }
    }

    /// <summary>Stops recording and takes the hooks out (CoopQA's offprobe stop).</summary>
    public static void Stop() {
        On = false;
        _enter?.Dispose();
        _exit?.Dispose();
        _enter = null;
        _exit = null;
        Last.Clear();
        Watched.Clear();
    }

    private static void OnEnter(System.Action<ActivateGameObject> orig, ActivateGameObject self) {
        orig(self);
        Record(self, "enter");
    }

    private static void OnExit(System.Action<ActivateGameObject> orig, ActivateGameObject self) {
        orig(self);
        if (self.resetOnExit) Record(self, "exit");
    }

    private static void Record(ActivateGameObject self, string when) {
        var target = self.Fsm?.GetOwnerDefaultTarget(self.gameObject);
        if (target == null) return;
        Switched(target, target.activeSelf,
            $"the game's FSM {self.Fsm!.GameObject?.name}/{self.Fsm.Name}/{self.State?.Name} ({when})");
    }

    /// <summary>An object switched (its activeSelf after the switch) by who.</summary>
    public static void Switched(GameObject go, bool on, string who) {
        if (go == null) return;
        if (Last.Count >= MaxRecorded) Last.Clear();
        Last[go.GetInstanceID()] = (on, who, Time.time, Time.frameCount);
    }

    /// <summary>A copy just made: each of its objects that was off then.</summary>
    public static void Made(GameObject copy, GameObject original) {
        foreach (var t in copy.GetComponentsInChildren<Transform>(true)) {
            if (!t.gameObject.activeSelf) Switched(t.gameObject, false, $"off when SSMP made the copy of {original.name}");
        }
    }

    /// <summary>SSMP switched go on (or played its particles): watched for being off in the hierarchy.</summary>
    public static void Watch(GameObject go, string who) {
        if (go == null) return;
        if (!go.activeInHierarchy) {
            Report(go, who, 0f);
            return;
        }

        Watched.Add((go, who, Time.unscaledTime, Time.unscaledTime + WatchS));
        if (_ticking) return;
        MonoBehaviourUtil.Instance.OnUpdateEvent += Tick;
        _ticking = true;
    }

    private static void Tick() {
        var now = Time.unscaledTime;
        for (var i = Watched.Count - 1; i >= 0; i--) {
            var (go, who, from, until) = Watched[i];
            if (go == null) {
                Watched.RemoveAt(i);
            } else if (!go.activeInHierarchy) {
                Report(go, who, now - from);
                Watched.RemoveAt(i);
            } else if (now > until) {
                Watched.RemoveAt(i);
            }
        }

        if (Watched.Count > 0) return;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= Tick;
        _ticking = false;
    }

    private static void Report(GameObject go, string who, float after) {
        var off = go.transform;
        while (off != null && off.gameObject.activeSelf) off = off.parent;
        var line = new StringBuilder($"(coop) off probe: {PathOf(go.transform)} switched on by {who} is off in the " +
                                     $"hierarchy {after:F3} s later, frame {Time.frameCount}: ");
        if (off == null) {
            line.Append("no object on its path is off (its scene not loaded?)");
        } else {
            line.Append($"nearest off {PathOf(off)}, ");
            line.Append(Last.TryGetValue(off.gameObject.GetInstanceID(), out var last)
                ? $"last switched {(last.On ? "on" : "off")} by {last.Who} {Time.time - last.At:F3} s before, frame {last.Frame}"
                : "no switch of it recorded");
            var root = off.root;
            var original = Entity.Entity.OriginalOf(root.gameObject);
            if (original != null) {
                var relative = off == root ? "" : RelativePath(root, off);
                var same = relative.Length == 0 ? original.transform : original.transform.Find(relative);
                line.Append(same == null
                    ? $"; the original {original.name} has no {relative}"
                    : $"; the original's {PathOf(same)} active self {same.gameObject.activeSelf}, in hierarchy " +
                      $"{same.gameObject.activeInHierarchy}");
            }
        }

        Logger.Info(line.ToString());
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    private static string RelativePath(Transform root, Transform t) =>
        t.parent == root ? t.name : RelativePath(root, t.parent) + "/" + t.name;
}
