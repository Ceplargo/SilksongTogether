using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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

    private static bool _echoing;  // this game is entering a state another game sent: not sent back
    private static string? _scene;
    private static readonly List<FsmStateAction> LeftOff = new();
    private static readonly HashSet<Fsm> Started = new();  // FSMs a State echo put into its state: none sends back
    private static readonly Dictionary<string, PlayMakerFSM> ByPath = new();  // this room's echoed FSMs, by FSM and path
    private static readonly Dictionary<string, Fsm> Leads = new();  // a Lead echo's FSM of each object name and FSM
    // a Lead echo is sent after its state's actions ran (EnterPostfix): its scene, path and place before them
    private static readonly Dictionary<FsmState, (string Scene, string Path, Vector3 At)> Pending = new();

    /// <summary>Every frame: a new room switches the actions an echo left off back on.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene == _scene) return;
        _scene = scene;
        foreach (var action in LeftOff) {
            if (action != null) action.Enabled = true;
        }

        LeftOff.Clear();
        Started.Clear();
        ByPath.Clear();
        Leads.Clear();
    }

    /// <summary>Before a state is entered: an echoed state this game's own FSM entered goes to the other games.</summary>
    public static void EnterPrefix(FsmState __instance) {
        try {
            var fsm = __instance.Fsm;
            if (Send == null || fsm == null || !StateEchoRule.Watches(fsm.Name)) return;
            var owner = fsm.GameObject;
            if (owner == null || !StateEchoRule.Watches(fsm.Name, owner.name)) return;
            if (StateEchoRule.Waits(owner.name, fsm.Name, __instance.Name)) Started.Remove(fsm);  // back where it waits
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

            if (!StateEchoRule.Sends(echo, _echoing, Started.Contains(fsm), host, fsm.LastTransition?.EventName)) return;
            var at = owner.transform.position;
            var scene = StateEchoRule.SentScene(echo, owner.scene.name, GameManager.SilentInstance?.sceneName);
            var sent = new Vector3(owner.transform.localScale.x, at.x, at.y);
            if (echo.Kind == StateEchoRule.Kind.Lead) {
                Pending[__instance] = (scene, PathOf(owner.transform), sent);
                return;
            }

            Send(scene, PathOf(owner.transform), fsm.Name, __instance.Name, sent, __instance.Actions.Length);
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
            if (fsm == null || !StateEchoRule.Plays(echo, fsm.ActiveStateName)) return;
            var state = fsm.FsmStates.FirstOrDefault(s => s.Name == packet.State);
            if (state == null) return;
            Debug.Log($"[BossRule] Echo of another game's {packet.Path} {packet.Fsm}: {packet.State} ({echo.Kind})");
            if (echo.Kind == StateEchoRule.Kind.Sounds) {
                foreach (var action in state.Actions.Where(a => StateEchoRule.IsSound(a.GetType().Name))) {
                    GameManager.SilentInstance?.StartCoroutine(PlaySound(action));
                }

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

    // a sound action as its state's entry plays it, after its own delay (the director's scream, about 0.7 s in)
    private static IEnumerator PlaySound(FsmStateAction action) {
        var delay = action.GetType().GetField("delay", BindingFlags.Public | BindingFlags.Instance)?.GetValue(action) as FsmFloat;
        var wait = delay?.Value ?? 0f;
        if (wait > 0f) yield return new WaitForSeconds(wait);
        try {
            if (delay != null) delay.Value = 0f;
            action.OnEnter();
        } finally {
            if (delay != null) delay.Value = wait;
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
