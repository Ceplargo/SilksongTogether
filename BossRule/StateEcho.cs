using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7 sounds B, Tasks 5b, 5c and 5d) The game side of <see cref="StateEchoRule"/>: a game whose room FSM enters an
/// echoed state sends it (scene, the object's path, FSM, state); another game in that room whose same FSM still waits
/// plays it. A State echo puts its FSM into that state with the actions that give, save, hold a hero or start a talk or
/// a fight switched off until the room is left, and turned the sender's way first; a Face echo only turns it; a Sounds
/// echo plays that state's sound actions alone, each after its own delay.
/// </summary>
internal static class StateEcho {
    /// <summary>Sends an echoed state (scene, path, FSM, state, the object's x scale, x and y, and how many of the state's
    /// actions ran) to the other games; null while not connected.</summary>
    public static System.Action<string, string, string, string, Vector3, int>? Send;

    /// <summary>Whether this game is its room's scene host (a Lead echo is the scene host's).</summary>
    public static System.Func<bool>? SceneHost;

    /// <summary>(0.7.1 sounds A) Another player's hero in this room, by their id (an echo's sender); null if not here.</summary>
    public static System.Func<ushort, GameObject?>? PlayerObject;

    private static bool _echoing;  // this game is entering a state another game sent: not sent back
    private static string? _scene;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    private static readonly List<FsmStateAction> LeftOff = new();
    private static readonly HashSet<Fsm> Started = new();  // FSMs a State echo put into its state: none sends back
    private static readonly Dictionary<string, PlayMakerFSM> ByPath = new();  // this room's echoed FSMs, by FSM and path
    private static readonly Dictionary<string, Fsm> Leads = new();  // a Lead echo's FSM of each object name and FSM
    // (0.7.1 sounds A) each FSM's copy of its Burst, played at the other players' heroes: its own stays this game's
    private static readonly Dictionary<PlayMakerFSM, GameObject> Bursts = new();
    // a Lead echo is sent after its state's actions ran (EnterPostfix): its scene, path and place before them
    private static readonly Dictionary<FsmState, (string Scene, string Path, Vector3 At)> Pending = new();

    // a Late echo this game sent or was told, by its FSM (a reloaded room's is a new one), and one now come to its wait
    private static readonly Dictionary<PlayMakerFSM, EchoState> Kept = new();
    private static PlayMakerFSM? _late;

    // a Scene echo playing here: who set it off, its echo, the state being played, the sounds it started and the actions of
    // this game's own FSM it keeps from stopping them
    private sealed class Scene(ushort doer, StateEchoRule.Echo echo, Fsm fsm) {
        public readonly ushort Doer = doer;
        public readonly Fsm Fsm = fsm;
        public readonly StateEchoRule.Echo Echo = echo;
        public Coroutine? Step;
        public FsmState? State;  // the one Step plays, and its next action
        public int Next;
        public readonly List<AudioSource> Sounds = new();
        public readonly List<FsmStateAction> Held = new();
    }

    private static readonly Dictionary<Fsm, Scene> Scenes = new();
    private static readonly HashSet<Fsm> OwnScenes = new();  // scenes this game's own player set off: told to their end

    /// <summary>Every frame: a new room switches the actions an echo left off back on.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (_late is { } late) {
            _late = null;
            if (late != null && scene == _scene && Kept.TryGetValue(late, out var told)) Received(told);
        }

        if (scene == _scene) return;
        _scene = scene;
        Kept.Clear();
        foreach (var action in LeftOff) {
            if (action != null) action.Enabled = true;
        }

        LeftOff.Clear();
        foreach (var fsm in Scenes.Keys.ToList()) Quiet(fsm);
        OwnScenes.Clear();
        Started.Clear();
        ByPath.Clear();
        Leads.Clear();
        Bursts.Clear();
    }

    /// <summary>Before a state is entered: an echoed state this game's own FSM entered goes to the other games.</summary>
    public static void EnterPrefix(FsmState __instance) {
        try {
            var fsm = __instance.Fsm;
            if (Send == null || fsm == null || !StateEchoRule.Watches(fsm.Name)) return;
            var owner = fsm.GameObject;
            if (owner == null || !StateEchoRule.Watches(fsm.Name, owner.name)) return;
            if (StateEchoRule.Waits(owner.name, fsm.Name, __instance.Name)) {
                Started.Remove(fsm);  // back where it waits
                if (Kept.Count > 0 && fsm.Owner is PlayMakerFSM waits && Kept.ContainsKey(waits)) _late = waits;
            }

            // a Lead's copy from its first state (its flight), so the scene host's first impact in a room plays here too
            var lead = StateEchoRule.LeadOf(owner.name, fsm.Name);
            if (lead != null) Leads[lead.Object + "/" + fsm.Name] = fsm;
            var echo = StateEchoRule.Of(owner.name, fsm.Name, __instance.Name);
            if (echo == null) return;
            var host = SceneHost?.Invoke() ?? true;
            if (echo.Kind == StateEchoRule.Kind.Lead) {
                // the other games' own copies are silent: the scene host's impacts play there instead
                var mute = StateEchoRule.Mutes(echo, host, fsm.LastTransition?.EventName);
                foreach (var action in __instance.Actions) {
                    if (StateEchoRule.LeadPlays(action.GetType().Name)) action.Enabled = !mute;
                }
            }

            if (!StateEchoRule.Sends(echo, _echoing, Started.Contains(fsm), host, fsm.LastTransition?.EventName,
                    PlaysNow(echo, fsm))) return;
            var at = owner.transform.position;
            var scene = StateEchoRule.SentScene(echo, owner.scene.name, GameManager.SilentInstance?.sceneName);
            var sent = new Vector3(owner.transform.localScale.x, at.x, at.y);
            if (echo.Kind == StateEchoRule.Kind.Lead) {
                Pending[__instance] = (scene, PathOf(owner.transform), sent);
                return;
            }

            if (echo.Kind == StateEchoRule.Kind.Scene) {
                if (!StateEchoRule.SceneSends(echo, __instance.Name, OwnScenes.Contains(fsm))) return;
                Quiet(fsm);  // this game's own scene plays now, not the other's
                if (StateEchoRule.Ends(echo, __instance.Name)) OwnScenes.Remove(fsm);
                else OwnScenes.Add(fsm);
            }

            Send(scene, PathOf(owner.transform), fsm.Name, __instance.Name, sent, __instance.Actions.Length);
            if (StateEchoRule.Keeps(echo) && fsm.Owner is PlayMakerFSM own) {
                Kept[own] = new EchoState { Scene = scene, Path = PathOf(owner.transform), Fsm = fsm.Name, State = __instance.Name };
            }
        } catch (System.Exception e) {
            Debug.LogWarning($"[BossRule] An echoed state is not sent: {e.GetBaseException().Message}");
        }
    }

    /// <summary>After a state is entered: a Lead echo goes with how many of its actions ran (a projectile's last bounce
    /// leaves its impact state before the shake and spark).</summary>
    public static void EnterPostfix(FsmState __instance) {
        try {
            if (Pending.Count == 0 || !Pending.TryGetValue(__instance, out var lead)) return;
            Pending.Remove(__instance);
            var fsm = __instance.Fsm;
            if (Send == null || fsm == null) return;
            var left = fsm.IsSwitchingState || fsm.ActiveState != __instance;
            Send(lead.Scene, lead.Path, fsm.Name, __instance.Name, lead.At,
                StateEchoRule.Ran(left, __instance.ActiveActionIndex, __instance.Actions.Length));
        } catch (System.Exception e) {
            Debug.LogWarning($"[BossRule] A lead echo is not sent: {e.GetBaseException().Message}");
        }
    }

    /// <summary>Before SSMP plays a copied action on this game's copy of an entity (a prefix on its
    /// EntityFsmActions.ApplyNetworkDataFromAction): a HostOnly state's sends are not played. The golem's copy replays his
    /// Break Floor's PLAT BREAK and BOB with its own targets; the platforms' own echoes carry the scene host's.</summary>
    public static bool AppliedPrefix(FsmStateAction action) {
        try {
            var fsm = action.Fsm;
            var owner = fsm?.GameObject;
            var state = action.State;
            if (fsm == null || owner == null || state == null) return true;
            var echo = StateEchoRule.Of(owner.name, fsm.Name, state.Name);
            return echo == null || !StateEchoRule.HostOnlyActs(action.GetType().Name) ||
                   !StateEchoRule.Silences(echo, SceneHost?.Invoke() ?? false);
        } catch (System.Exception e) {
            Debug.LogWarning($"[BossRule] A copied action is played as sent: {e.GetBaseException().Message}");
            return true;
        }
    }

    /// <summary>Another player came into this room: it is told this room's Late echoes, which it missed.</summary>
    public static void Joined() {
        foreach (var told in Kept.Where(k => k.Key != null).Select(k => k.Value)) {
            Send?.Invoke(told.Scene, told.Path, told.Fsm, told.State, Vector3.zero, 0);
        }
    }

    /// <summary>Another game's echoed state: played here when this game's own FSM still waits.</summary>
    public static void Received(EchoState packet) {
        try {
            if (packet.Scene != GameManager.SilentInstance?.sceneName) return;
            var echo = StateEchoRule.Of(packet.Path.Substring(packet.Path.LastIndexOf('/') + 1), packet.Fsm, packet.State);
            if (echo == null) return;
            if (echo.Kind == StateEchoRule.Kind.Lead) {
                PlayLead(echo, packet);
                return;
            }

            var fsm = FsmAt(packet.Fsm, packet.Scene, packet.Path);
            if (fsm == null) return;
            if (StateEchoRule.Keeps(echo)) Kept[fsm] = packet;
            if (StateEchoRule.ShowsBurst(echo)) Burst(fsm, echo.Burst!, packet.Player);
            if (!StateEchoRule.Plays(echo, fsm.ActiveStateName, PlaysNow(echo, fsm.Fsm))) return;
            var state = fsm.FsmStates.FirstOrDefault(s => s.Name == packet.State) ?? InTemplate(fsm, packet.State);
            if (state == null) return;
            Debug.Log($"[BossRule] Echo of another game's {packet.Path} {packet.Fsm}: {packet.State} ({echo.Kind})");
            if (echo.Kind == StateEchoRule.Kind.Sounds) {
                foreach (var action in state.Actions.Where(a => StateEchoRule.IsSound(a.GetType().Name))) {
                    GameManager.SilentInstance?.StartCoroutine(PlaySound(action, fsm.gameObject));
                }

                return;
            }

            if (echo.Kind == StateEchoRule.Kind.Scene) {
                Follow(echo, fsm.Fsm, state, packet.Player);
                return;
            }

            // the sender's facing: the flea leaves the way its waker turned it; the prince's Tele Out flips from it
            var t = fsm.transform;
            var scale = t.localScale;
            if (packet.ScaleX != 0f && Mathf.Sign(scale.x) != Mathf.Sign(packet.ScaleX)) {
                t.localScale = new Vector3(-scale.x, scale.y, scale.z);
            }

            if (echo.Kind == StateEchoRule.Kind.Face) return;
            foreach (var action in fsm.FsmStates.SelectMany(s => s.Actions)) {
                if (!action.Enabled || !StateEchoRule.LeavesOff(action.GetType().Name)) continue;
                action.Enabled = false;
                LeftOff.Add(action);
            }

            Started.Add(fsm.Fsm);
            _echoing = true;
            try {
                fsm.SetState(packet.State);
            } finally {
                _echoing = false;
            }
        } catch (System.Exception e) {
            Debug.LogWarning($"[BossRule] Another game's echoed state did not play: {e.GetBaseException().Message}");
        }
    }

    /// <summary>A player left the room or the game (null: this game's connection ended): the scenes they set off end
    /// here.</summary>
    public static void Left(ushort? player) {
        foreach (var fsm in Scenes.Where(s => player == null || s.Value.Doer == player).Select(s => s.Key).ToList()) Quiet(fsm);
    }

    // the doer's scene came to a state: what it was playing here ends as its state's exit ends it, and this state plays
    private static void Follow(StateEchoRule.Echo echo, Fsm fsm, FsmState state, ushort doer) {
        if (!Scenes.TryGetValue(fsm, out var scene)) {
            if (echo.Last!.Contains(state.Name)) return;  // came in after it began: nothing of it plays here
            Scenes[fsm] = scene = new Scene(doer, echo, fsm);
            // the Conductor here is in Idle after each cough, and Idle stops his song
            foreach (var stop in fsm.States.Where(s => echo.Last!.Contains(s.Name)).SelectMany(s => s.Actions)) {
                if (!stop.Enabled || !stop.GetType().Name.StartsWith("AudioStop")) continue;
                stop.Enabled = false;
                scene.Held.Add(stop);
            }

            // (0.7.1 looks) and his own random coughs wait for its end (StateEchoRule.Hushes)
            Hush(scene, true);
        }

        var game = GameManager.SilentInstance;
        if (scene.Step != null) game.StopCoroutine(scene.Step);
        // the doer's state ran to its end, and this game's is still in a wait of it (its word came first): the rest now
        if (scene.State is { } was && StateEchoRule.Finished(was.Transitions.Select(t => (t.EventName, t.ToState)), state.Name)) {
            while (scene.Next < was.Actions.Length) Act(was, was.Actions[scene.Next++], scene);
        }

        scene.Step = game.StartCoroutine(Play(state, scene));
        if (!StateEchoRule.Ends(echo, state.Name)) return;
        Release(scene);
        Scenes.Remove(fsm);
    }

    // a state's actions in their order, with its waits when it runs them one after another
    private static IEnumerator Play(FsmState state, Scene scene) {
        scene.State = state;
        scene.Next = 0;
        while (scene.Next < state.Actions.Length) {
            var action = state.Actions[scene.Next++];
            if (action is HutongGames.PlayMaker.Actions.Wait wait) {
                if (state.IsSequence) yield return new WaitForSeconds(wait.time.Value);
            } else {
                Act(state, action, scene);
            }
        }
    }

    private static void Act(FsmState state, FsmStateAction action, Scene scene) {
        try {
            var detail = action switch {
                HutongGames.PlayMaker.Actions.CallMethodProper call => call.behaviour.Value,
                HutongGames.PlayMaker.Actions.SendEventToRegister send => send.eventName.Value,
                HutongGames.PlayMaker.Actions.SendEventByName byName => byName.sendEvent.Value,
                _ => null
            };
            if (!StateEchoRule.SceneActs(action.GetType().Name, detail, scene.Echo)) return;
            // a clip on the scene's own character only (the Druid's on the talker's hero are that player's own)
            if (action is HutongGames.PlayMaker.Actions.Tk2dPlayAnimationWithEvents clip &&
                state.Fsm.GetOwnerDefaultTarget(clip.gameObject) != state.Fsm.GameObject) return;
            action.Init(state);
            if (action is HutongGames.PlayMaker.Actions.AudioPlaySimple sound &&
                state.Fsm.GetOwnerDefaultTarget(sound.gameObject) is { } from && from.TryGetComponent<AudioSource>(out var source)) {
                scene.Sounds.Add(source);
            }

            action.OnEnter();
            // the clip plays on, its events for this game's own FSM (which waits elsewhere) taken off at once
            if (action is HutongGames.PlayMaker.Actions.Tk2dPlayAnimationWithEvents) action.OnExit();
        } catch (System.Exception e) {
            Debug.LogWarning($"[BossRule] A followed scene's {action.GetType().Name} did not play: {e.GetBaseException().Message}");
        }
    }

    // a scene cut short: its sounds stop and its last states quiet the rest (the shake, the dust, the statues)
    private static void Quiet(Fsm fsm) {
        if (!Scenes.TryGetValue(fsm, out var scene)) return;
        Scenes.Remove(fsm);
        Debug.Log($"[BossRule] The followed scene of {fsm.Name} ends here: its player left, or this game's own began");
        if (scene.Step != null) GameManager.SilentInstance?.StopCoroutine(scene.Step);
        foreach (var source in scene.Sounds) {
            if (source != null) source.Stop();
        }

        foreach (var name in scene.Echo.Last!) {
            if (fsm.States.FirstOrDefault(s => s.Name == name) is not { } state) continue;
            foreach (var action in state.Actions) Act(state, action, scene);
        }

        Release(scene);
    }

    private static void Release(Scene scene) {
        foreach (var action in scene.Held) action.Enabled = true;
        scene.Held.Clear();
        Hush(scene, false);
    }

    // (0.7.1 looks) this game's own random waits that send the echo's Hush, off while the scene plays and on after it;
    // the state in one is entered again, so a wait already running is dropped or a new one starts
    private static void Hush(Scene scene, bool on) {
        try {
            var fsm = scene.Fsm;
            if (scene.Echo.Hush == null || fsm?.GameObject == null) return;
            var waits = fsm.States.SelectMany(s => s.Actions).OfType<HutongGames.PlayMaker.Actions.WaitRandom>()
                .Where(w => StateEchoRule.Hushes(scene.Echo, w.GetType().Name, w.finishEvent?.Name)).ToList();
            if (waits.Count == 0) return;
            foreach (var wait in waits) wait.Enabled = !on;
            if (fsm.IsSwitchingState || fsm.ActiveState is not { } at || !at.Actions.Any(a => waits.Contains(a))) return;
            _echoing = true;
            try {
                fsm.SetState(at.Name);
            } finally {
                _echoing = false;
            }
        } catch (System.Exception e) {
            Debug.LogWarning($"[BossRule] A followed scene's hush did not change: {e.GetBaseException().Message}");
        }
    }

    // the scene host's impact, played here at its place with this room's copy of its FSM (none yet: not heard)
    private static void PlayLead(StateEchoRule.Echo echo, EchoState packet) {
        if (!StateEchoRule.PlaysLead(echo, SceneHost?.Invoke() ?? true)) return;
        if (!Leads.TryGetValue(echo.Object + "/" + packet.Fsm, out var fsm) || fsm.GameObject == null) return;
        var state = fsm.GetState(packet.State);
        if (state == null) return;
        // its sound and spark come from its own place (the actions' spawn point is the projectile): this room's copy is
        // put at the scene host's place for them, and back
        var t = fsm.GameObject.transform;
        var was = t.position;
        try {
            t.position = new Vector3(packet.X, packet.Y, was.z);
            var types = state.Actions.Select(a => a.GetType().Name).ToList();
            foreach (var i in StateEchoRule.LeadPlayed(types, packet.Ran)) state.Actions[i].OnEnter();
        } finally {
            t.position = was;
        }
    }

    // this room's FSM of that name at that path, found once
    private static PlayMakerFSM? FsmAt(string fsmName, string scene, string path) {
        var key = fsmName + "|" + path;
        if (ByPath.TryGetValue(key, out var found) && found != null) return found;
        found = Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)
            .FirstOrDefault(f => f.FsmName == fsmName && f.gameObject.scene.name == scene && PathOf(f.transform) == path);
        if (found != null) ByPath[key] = found;
        return found;
    }

    // a state of a template the FSM runs inside one of its own (the Conductor's melody), given that FSM's objects as its run gives them
    private static FsmState? InTemplate(PlayMakerFSM fsm, string name) {
        foreach (var run in fsm.FsmStates.SelectMany(s => s.Actions).OfType<HutongGames.PlayMaker.Actions.RunFSM>()) {
            var inner = AccessTools.Field(typeof(HutongGames.PlayMaker.Actions.RunFSMAction), "runFsm").GetValue(run) as Fsm;
            if (inner?.States.FirstOrDefault(s => s.Name == name) is not { } state) continue;
            run.fsmTemplateControl.UpdateValues();
            run.fsmTemplateControl.ApplyOverrides(inner);
            return state;
        }

        return null;
    }

    // the echo's Plays bool in this game's FSM (none: true)
    private static bool PlaysNow(StateEchoRule.Echo echo, Fsm fsm) =>
        echo.Plays == null || fsm.Variables.GetFsmBool(echo.Plays).Value;

    // a sound action as its state's entry plays it, after its own delay (the director's scream, about 0.7 s in); one that
    // plays at this game's hero (a spa's healing) plays at the FSM's object instead: the hero it is for is the sender's
    private static IEnumerator PlaySound(FsmStateAction action, GameObject from) {
        var spot = action.GetType().GetField("spawnPoint", BindingFlags.Public | BindingFlags.Instance)?.GetValue(action)
            as FsmGameObject;
        var delay = action.GetType().GetField("delay", BindingFlags.Public | BindingFlags.Instance)?.GetValue(action) as FsmFloat;
        var wait = delay?.Value ?? 0f;
        if (wait > 0f) yield return new WaitForSeconds(wait);
        var hero = HeroController.instance;
        var own = spot?.Value;
        var moved = own != null && hero != null && own == hero.gameObject;
        if (spot != null && Gone(own, from, moved)) yield break;
        try {
            if (delay != null) delay.Value = 0f;
            if (moved) spot!.Value = from;
            action.OnEnter();
        } finally {
            if (delay != null) delay.Value = wait;
            if (moved) spot!.Value = own;
        }
    }

    // (0.7.4) whether the sound's place went with its room during the delay: the game's action would throw on it
    [MethodImpl(MethodImplOptions.NoInlining)] // a probe skips it: the error, as before
    private static bool Gone(GameObject? own, GameObject from, bool moved) => own == null || moved && from == null;

    // (0.7.1 sounds A, NOTES 3120) a spa's healing look at the sender's hero, as its Do Effect? shows it at its own game's:
    // the burst put there and played (SetPositionToObject2D, PlayParticleEmitter), the hero flashed (DoSpriteFlash,
    // flashSoulGet). On a copy of the burst, so this game's own healing burst is not moved
    private static void Burst(PlayMakerFSM fsm, string variable, ushort player) {
        var hero = PlayerObject?.Invoke(player);
        var burst = fsm.FsmVariables.GetFsmGameObject(variable)?.Value;
        if (hero == null || burst == null) return;
        if (!Bursts.TryGetValue(fsm, out var copy) || copy == null) {
            Bursts[fsm] = copy = Object.Instantiate(burst, burst.transform.parent);
        }

        var at = hero.transform.position;
        copy.transform.position = new Vector3(at.x, at.y, copy.transform.position.z);
        if (copy.TryGetComponent<ParticleSystem>(out var particles)) particles.Play();
        if (hero.TryGetComponent<SpriteFlash>(out var flash)) flash.flashSoulGet();
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
