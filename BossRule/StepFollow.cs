using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.5 World B, UNDERSTORE) The game side of <see cref="StepFollows"/>: the scene host's game tells the room each
/// grind platform's drop (with its sprite and flip) and each junk chute's flow or pause as its FSM comes into it; a game
/// that is not the scene host leaves those FSMs' own DROP, DROP SELF, START and STOP alone and takes each told step.
/// A platform a following game left waiting starts again once that game takes the room over.
/// </summary>
internal static class StepFollow {
    public const string Prefix = StepFollows.Prefix;
    // a room's objects come up over its first moments, as ClockFollow looks for its hazards
    private const float LookEvery = 0.25f;
    private const float LookFor = 3.0f;

    /// <summary>Sends a room word to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game is its room's scene host; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    /// <summary>Whether this game is in a co-op session; set by the client add-on.</summary>
    public static Func<bool>? Connected;

    private static string? _scene;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    private static float _sceneAt;
    private static float _nextLook;
    private static bool _letting;
    private static readonly Dictionary<string, (PlayMakerFSM Fsm, int Kind)> Steps = new();
    private static readonly Dictionary<string, (string State, float Since)> Seen = new();
    private static readonly Dictionary<string, (float X, float At)> Early = new();  // told places that came first
    private static readonly HashSet<string> Logged = new();
    private static readonly Dictionary<Fsm, int> Kinds = new();
    private static readonly Dictionary<Fsm, (string Event, string State)> Left = new();  // StepFollows.GivesLeft

    /// <summary>Every frame: this room's followed FSMs; the scene host's game tells each told step it comes into.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            _sceneAt = Time.unscaledTime;
            _nextLook = 0f;
            Steps.Clear();
            Seen.Clear();
            Early.Clear();
            Logged.Clear();
            Kinds.Clear();
            Asked.Clear();
            Left.Clear();
            return;
        }

        if (scene == null) return;
        if (Time.unscaledTime >= _nextLook && Time.unscaledTime <= _sceneAt + LookFor) {
            _nextLook = Time.unscaledTime + LookEvery;
            Look();
        }

        if (Steps.Count == 0) return;
        var host = SceneHost?.Invoke() == true;
        foreach (var (path, (fsm, kind)) in Steps) {
            if (fsm == null || !fsm.enabled || fsm.ActiveStateName is not { } state) continue;
            var now = Time.unscaledTime;
            if (!Seen.TryGetValue(path, out var seen) || seen.State != state) {
                Seen[path] = (state, now);
                if (Left.TryGetValue(fsm.Fsm, out var old) && old.State != state) Left.Remove(fsm.Fsm);
                if (host && Follows() && StepFollows.Tells(kind, state) && !StepFollows.OnEvent(kind)) {
                    Tell(scene, path, fsm, kind, state);
                }

                if (!host && StepFollows.Places(kind) && StepFollows.Tells(kind, state) && Early.Remove(path, out var told)
                    && StepFollows.StillKept(now - told.At)) Place(fsm, told.X);
                continue;
            }

            if (host && Left.Remove(fsm.Fsm, out var left) && GivesLeft()) {
                fsm.SendEvent(left.Event);
                Debug.Log($"[BossRule] Step follow: {path} goes on by its own {left.Event} in this game ({scene})");
                continue;
            }

            if (StepFollows.Restarts(kind, host, state, now - seen.Since)
                && (!StepFollows.Picks(kind) || fsm.FsmVariables.GetFsmBool("Drop Self") is { Value: true })) {
                Seen[path] = (state, now);
                fsm.SetState(state);  // its WaitBool again (DROP SELF in 1 s), or its WaitRandom
                Debug.Log($"[BossRule] Step follow: {path} starts again in this game ({scene})");
            }
        }
    }

    private static void Tell(string scene, string path, PlayMakerFSM fsm, int kind, string state) {
        var pick = "";
        var flip = 0;
        if (StepFollows.Picks(kind) && fsm.FsmVariables.GetFsmGameObject("Sprite Crt")?.Value is { } sprite) {
            pick = sprite.name;
            var scale = sprite.transform.localScale;
            flip = OwnClocks.FlipOf(scale.x, scale.y);
        }

        if (StepFollows.Places(kind)) pick = StepFollows.PlaceWord(fsm.transform.position.x);
        Send?.Invoke(scene, Prefix + StepFollows.Word(path, state, pick, flip));
    }

    /// <summary>A told step from the scene host's game: a following game takes it.</summary>
    public static void Echo(string word) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene == null || !Follows() || !StepFollows.TryParse(word, out var path, out var state, out var pick, out var flip)) return;
        if (state == StepFollows.Wake) {
            if (SceneHost?.Invoke() == true) WakeOwn(scene, path);
            return;
        }

        if (SceneHost?.Invoke() == true) return;
        if (!Steps.ContainsKey(path)) Look();
        if (!Steps.TryGetValue(path, out var step) || step.Fsm == null || !step.Fsm.enabled) return;
        var (fsm, kind) = step;
        if (StepFollows.PlaceOf(kind, pick) is { } x) {
            var now = Time.unscaledTime;
            var seen = Seen.TryGetValue(path, out var s) ? s : (State: "", Since: now);
            var takes = StepFollows.PlacingOf(kind, seen.State, now - seen.Since);
            if (takes == StepFollows.Placing.Now) Place(fsm, x);
            else if (takes == StepFollows.Placing.AsItComes) Early[path] = (x, now);
            return;
        }

        var enter = StepFollows.EnterOf(kind, state);
        if (StepFollows.Picks(kind)) TakeDrop(fsm, enter, pick, flip);
        else if (fsm.ActiveStateName != enter) Let(fsm, enter);
        if (Logged.Add(path)) Debug.Log($"[BossRule] Step follow: {path} took the scene host's {state} {pick} {flip} ({scene})");
    }

    /// <summary>A following game's hero is in this FSM's range: the scene host's game wakes its own (from Idle only), whose
    /// told steps then reach every game.</summary>
    private static void WakeOwn(string scene, string path) {
        if (!Steps.ContainsKey(path)) Look();
        if (!Steps.TryGetValue(path, out var step) || step.Fsm == null || !step.Fsm.enabled) return;
        var wake = StepFollows.WakeEventOf(step.Kind, step.Fsm.ActiveStateName ?? "");
        if (wake.Length == 0) return;
        step.Fsm.SendEvent(wake);
        if (Logged.Add(path + StepFollows.Wake)) Debug.Log($"[BossRule] Step follow: {path} woken for another player ({scene})");
    }

    /// <summary>A platform drops as the scene host's did: from its top again, with the scene host's sprite and flip.</summary>
    private static void TakeDrop(PlayMakerFSM fsm, string enter, string pick, int flip) {
        var vars = fsm.FsmVariables;
        var sprite = vars.GetFsmGameObject("Sprite Crt");
        var damager = vars.GetFsmGameObject("Damager");
        var collider = vars.GetFsmGameObject("Plat Collider");
        // whatever its last drop left on, as its Under and Land Grind would turn it off
        if (sprite?.Value != null) sprite.Value.SetActive(false);
        if (damager?.Value != null) damager.Value.SetActive(false);
        Let(fsm, enter);  // Choose Sprite: back at its top, its own random pick on
        if (sprite == null || vars.GetFsmGameObject(pick)?.Value is not { } want) return;
        if (sprite.Value != want) {
            if (sprite.Value != null) sprite.Value.SetActive(false);
            if (damager?.Value != null) damager.Value.SetActive(false);
            sprite.Value = want;
            if (damager != null) damager.Value = Named(want.transform, "Damager");
            if (collider != null) collider.Value = Named(want.transform, "Plat Collider");
            if (damager?.Value != null) damager.Value.SetActive(true);
            want.SetActive(true);
        }

        var scale = want.transform.localScale;
        want.transform.localScale = new Vector3(Mathf.Abs(scale.x) * ((flip & 1) != 0 ? -1f : 1f),
                                                Mathf.Abs(scale.y) * ((flip & 2) != 0 ? -1f : 1f), scale.z);
    }

    private static void Place(PlayMakerFSM fsm, float x) {
        var at = fsm.transform.position;
        Debug.Log($"[BossRule] Step follow: {fsm.name} stands at the scene host's x {x:F2}, not {at.x:F2}");
        fsm.transform.position = new Vector3(x, at.y, at.z);
        if (Mathf.Abs(x - at.x) < 0.01f) return;
        // its warning's dust already in the air stays where it was thrown up: thrown up again here
        foreach (var dust in fsm.GetComponentsInChildren<ParticleSystem>()) {
            if (!dust.isPlaying) continue;
            dust.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.Play(false);
        }
    }

    private static void Let(PlayMakerFSM fsm, string state) {
        _letting = true;
        try {
            fsm.SetState(state);
        } finally {
            _letting = false;
        }
    }

    /// <summary>Harmony prefix on Fsm.ProcessEvent: a game that is not its room's scene host leaves a followed FSM's own
    /// steps to the scene host's words; the scene host's game tells a one-frame step as its FSM takes the event that
    /// enters it (StepFollows.TellsOnEvent).</summary>
    public static bool ProcessEventPrefix(Fsm __instance, FsmEvent fsmEvent) {
        if (_letting || fsmEvent == null || Connected?.Invoke() != true) return true;
        // its kind once per FSM: a GameObject's name is a new string on each read, and this runs for every event
        if (!Kinds.TryGetValue(__instance, out var kind)) {
            kind = __instance.Owner is PlayMakerFSM owner ? StepFollows.KindOf(owner.gameObject.name, owner.FsmName) : -1;
            Kinds[__instance] = kind;
        }

        if (kind < 0) return true;
        if (StepFollows.OnEvent(kind) && !FollowsOneFrame()) return true;
        var state = __instance.ActiveStateName;
        if (SceneHost?.Invoke() == true) {
            if (StepFollows.OnEvent(kind) && Follows()) TellOnEvent(__instance, kind, state, fsmEvent.Name);
            return true;
        }

        if (!StepFollows.Blocks(kind, fsmEvent.Name, state) || !Follows()) return true;
        if (StepFollows.Wakes(kind, state, fsmEvent.Name)) AskWake(__instance);
        else if (StepFollows.GivesLeft(__instance.GameObjectName, fsmEvent.Name)) Left[__instance] = (fsmEvent.Name, state);
        return false;
    }

    /// <summary>The scene host's game: an FSM of a kind told on events takes one whose transition enters a told state.
    /// </summary>
    private static void TellOnEvent(Fsm fsm, int kind, string? state, string eventName) {
        if (fsm.Owner is not PlayMakerFSM owner || GameManager.SilentInstance?.sceneName is not { } scene) return;
        var to = "";
        foreach (var t in fsm.ActiveState?.Transitions ?? []) {
            if (t.EventName == eventName) {
                to = t.ToState;
                break;
            }
        }

        if (to.Length == 0 || !StepFollows.TellsOnEvent(kind, to)) return;
        var path = PathOf(owner.transform);
        Send?.Invoke(scene, Prefix + StepFollows.Word(path, to, "", 0));
        if (Logged.Add(path + "(told)")) Debug.Log($"[BossRule] Step follow: {path} told the room its {state} {eventName} to {to} ({scene})");
    }

    /// <summary>Whether a kind told on events (the roar spikes' holders) is followed. Not inlined: the roar spikes'
    /// twin skips it (CoopQA skip; the method returns false), so each game picks its own holder again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsOneFrame() => true;

    // a following game's hero in range sends ENTER every frame: one ask each AskEvery
    private const float AskEvery = 0.5f;
    private static readonly Dictionary<Fsm, float> Asked = new();

    private static void AskWake(Fsm fsm) {
        if (fsm.Owner is not PlayMakerFSM owner || GameManager.SilentInstance?.sceneName is not { } scene) return;
        var now = Time.unscaledTime;
        if (Asked.TryGetValue(fsm, out var at) && now - at < AskEvery) return;
        Asked[fsm] = now;
        Send?.Invoke(scene, Prefix + StepFollows.Word(PathOf(owner.transform), StepFollows.Wake, "", 0));
    }

    /// <summary>Whether the follow is on. Not inlined: the walk pass's twin skips it (CoopQA skip; the method returns
    /// false), so each game runs its platforms and chutes by itself.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    /// <summary>Whether a chute left waiting goes on once this game takes its room over. Not inlined: chute_left's twin skips
    /// it, and the chute stands for good.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool GivesLeft() => true;

    private static void Look() {
        foreach (var fsm in RoomScan.All<PlayMakerFSM>()) {
            var kind = StepFollows.KindOf(fsm.gameObject.name, fsm.FsmName);
            if (kind >= 0) Steps.TryAdd(PathOf(fsm.transform), (fsm, kind));
        }
    }

    /// <summary>The first child of t (at any depth) of that name, as FindNamedChild finds it.</summary>
    private static GameObject? Named(Transform t, string name) {
        foreach (Transform c in t) {
            if (c.name == name) return c.gameObject;
            if (Named(c, name) is { } deeper) return deeper;
        }

        return null;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
