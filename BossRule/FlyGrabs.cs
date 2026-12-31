using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SSMP.Api.Client;
using UnityEngine;
using UnityEngine.Audio;

namespace BossRule;

/// <summary>
/// (0.7.4) A Gloomfly holds either player (FlyGrab), by the Slab Jailer's way (JailerCatches). In a game that follows the
/// room, SSMP's copy of a fly has its grab box, on while the room's dashes, and its whole Control, switched off. When that
/// game's own hero meets the box, the copy's Control runs there from Grab Start to its end: the game's own hold, presses,
/// bites and release, on the hero it caught (SSMP leaves the room's clips and steps for that copy out meanwhile,
/// TakeoverStates.RunsOwnCatch). The room is told of each step seen or heard; the game running it takes its fly through the
/// same, on that player's copy, with the steps on its own hero off, and kills it as the hold ends, as a hold's end does.
/// Every game keeps who is held: one that takes the room over goes on with the hold, its own hero's or another's.
/// </summary>
internal static class FlyGrabs {
    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game runs the room; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private static string? _room;
    private static float _nextLook;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;

    // this game's own hero, held by a copy
    private static PlayMakerFSM? _copy;
    private static bool _holding, _refused;
    private static int _id;
    private static float? _goneAt;
    private static FsmVariables? _had;  // the copy's own, read after it went
    private static readonly List<FsmStateAction> Quiet = [];  // its death, which is the room's
    private static readonly List<TransitionToAudioSnapshot> Music = [];

    // the flies that hold another player, by SSMP's id, and those this game shows it with
    private static readonly Dictionary<int, string> Held = new();
    private static readonly Dictionary<int, Shown> Shows = new();

    private class Shown {
        public PlayMakerFSM Control = null!;
        public string Player = "";
        public readonly List<FsmStateAction> Off = [];
        public readonly List<(FsmState State, FsmTransition[] Own)> Ways = [];
        public readonly List<(FsmStateAction Step, FieldInfo Field, object Own)> Aimed = [];
    }

    /// <summary>The switch gloomfly_hold's twin turns off (a skipped bool method returns false): only the hero of the game
    /// that runs the room is held.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Catches() => true;

    /// <summary>The switch of gloomfly_hold's twin +hurt. A fly's body doesn't hurt from its dash to the end of a hold, but the
    /// room's fly goes on until the word of the hold reaches it: caught as the dash ended, the player was hurt by the copy
    /// told so late, and a hurt ends a hold.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HoldsHarmless() => true;

    /// <summary>A holding fly's body doesn't hurt, whatever it was told. The end of its next dash turns that on again.</summary>
    private static void Harmless(PlayMakerFSM fly) {
        if (HoldsHarmless() && fly.TryGetComponent<DamageHero>(out var body)) body.enabled = false;
    }

    /// <summary>Every frame, out of a session too: a hero held as the connection went is let go.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _room) {
            if (_holding) Free(HeroController.SilentInstance, "its room was left");
            _room = scene;
            _nextLook = 0f;
            Held.Clear();
            Shows.Clear();  // the flies went with their room
        }

        if (!FlyGrab.HasFlies(scene)) return;
        if (_holding) Follow();
        if (Time.unscaledTime >= _nextLook) {
            _nextLook = Time.unscaledTime + 0.25f;
            Look();
        }

        foreach (var (id, shown) in Shows.ToList()) {
            if (Alive(shown.Control) && FlyGrab.Holds(shown.Control.ActiveStateName)) continue;
            // killed meanwhile: the held player's game lets its hero go
            EndShow(id);
            Held.Remove(id);
            Tell(id, FlyGrab.No, true, shown.Player);
        }
    }

    /// <summary>The copies' grab boxes tell which hero they met, and a fly this game now runs goes on with a hold it was told
    /// of (the room changed hands).</summary>
    private static void Look() {
        var runs = SceneHost?.Invoke() == true;
        foreach (var (id, original, copy) in Flies()) {
            if (runs && original && FlyGrab.CanShow(Alive(original), original!.ActiveStateName)) {
                if (Held.TryGetValue(id, out var player)) Show(id, original, FlyGrab.Rest, player);
                // taken over from a game whose own hero it held: its Die would let this one's go
                else original.FsmVariables.FindFsmBool("Grabbing Hero").Value = false;
            }

            if (copy.transform.Find("Grab Collider") is not { } box || !box || box.GetComponent<FlyBox>()) continue;
            box.gameObject.AddComponent<FlyBox>().Control = copy;
            foreach (var state in copy.FsmStates.Where(s => FlyGrab.Told.Contains(s.Name))) {
                var name = state.Name;
                var tells = new Tells { Do = () => Step(copy, name) };
                tells.Init(state);
                state.Actions = state.Actions.Append(tells).ToArray();
            }
        }
    }

    /// <summary>SSMP's entities that are Gloomflies: the id every game knows one by, this game's own and its copy.</summary>
    private static IEnumerable<(int Id, PlayMakerFSM? Original, PlayMakerFSM Copy)> Flies() {
        if (Copies?.GetValue(null) is not IDictionary copies) yield break;
        foreach (var entity in copies.Values) {
            var pair = Traverse.Create(entity).Property("Object");
            if (Control(pair.Property("Client").GetValue() as GameObject) is not { } copy) continue;
            yield return (Convert.ToInt32(Traverse.Create(entity).Property("Id").GetValue()),
                Control(pair.Property("Host").GetValue() as GameObject), copy);
        }
    }

    private static readonly FieldInfo? Copies =
        AccessTools.Field(typeof(ClientAddon).Assembly.GetType("SSMP.Game.Client.Entity.Entity", true), "CopyObjects");

    private static PlayMakerFSM? Control(GameObject? fly) =>
        fly && fly!.name.StartsWith("Gloomfly(", StringComparison.Ordinal)
            ? fly.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control") : null;

    private static bool Alive(PlayMakerFSM? fly) =>
        fly && fly!.isActiveAndEnabled && !fly.GetComponent<HealthManager>().isDead;

    /// <summary>A body met a copy's grab box: this game's own hero is held there and then, as Detect Grab does in the game
    /// running the fly.</summary>
    internal static void Entered(PlayMakerFSM copy, Collider2D other) {
        if (_holding || _room == null || !other.CompareTag("HeroBox") || HeroController.SilentInstance is not { } hero || !hero ||
            !other.transform.IsChildOf(hero.transform) || SceneHost?.Invoke() == true || !Catches() ||
            FSMUtility.GetBool(PlayMakerFSM.FindFsmOnGameObject(hero.gameObject, "Roar and Wound States"), "Is Grabbed") ||
            !hero.CanBeGrabbed() || hero.WillDoBellBindHit(true)) return;
        var id = Flies().FirstOrDefault(f => f.Copy == copy);
        if (!id.Copy || Held.ContainsKey(id.Id)) return;
        (_copy, _id, _holding, _refused, _goneAt, _had) = (copy, id.Id, true, false, null, copy.FsmVariables);
        Quiet.AddRange(copy.FsmStates.Where(s => FlyGrab.Ends(s.Name)).SelectMany(s => s.Actions).Where(a => a.Enabled && a is not AudioStop));
        foreach (var step in Quiet) step.Enabled = false;
        Music.AddRange(copy.FsmStates.First(s => s.Name == "Ungrab").Actions.OfType<TransitionToAudioSnapshot>());
        Debug.Log($"[BossRule] Gloomfly {_id}: its copy caught this game's hero at {hero.transform.position} ({_room})");
        Harmless(copy);
        JailerCatches.Run(copy, FlyGrab.First);
    }

    /// <summary>A told state of a copy's hold has run.</summary>
    private static void Step(PlayMakerFSM copy, string state) {
        if (_holding && copy == _copy) Tell(_id, state, copy.transform.localScale.x > 0f);
    }

    /// <summary>After SSMP placed the copy where the room's fly is, a delay late: it is on the hero it holds.</summary>
    internal static void Place(PlayMakerFSM copy) {
        if (!_holding || copy != _copy || !copy.enabled || HeroController.SilentInstance is not { } hero || !hero) return;
        var (at, own) = (hero.transform.position, copy.transform.position);
        copy.transform.position = new Vector3(at.x, at.y, own.z);
        Harmless(copy);
    }

    private static void Follow() {
        var hero = HeroController.SilentInstance;
        var runs = _copy && _copy!.isActiveAndEnabled;
        if (runs) _goneAt = null;
        else _goneAt ??= Time.unscaledTime;
        var original = runs || SceneHost?.Invoke() != true ? null : Flies().FirstOrDefault(f => f.Id == _id).Original;
        switch (FlyGrab.Step(runs, runs ? _copy!.ActiveStateName : null, _refused, !hero || hero.cState.transitioning, Alive(original),
                    runs ? 0f : Time.unscaledTime - _goneAt!.Value)) {
            case FlyGrab.Next.Ended:
                Debug.Log($"[BossRule] Gloomfly {_id}: its hold of this game's hero is over ({_room})");
                Done();
                break;
            case FlyGrab.Next.TakesOriginal:
                Debug.Log($"[BossRule] Gloomfly {_id}: its copy went, this game's own goes on with its hold ({_room})");
                var own = original!.FsmVariables;
                own.FindFsmInt("Struggle HP").Value = _had!.FindFsmInt("Struggle HP").Value;
                foreach (var timer in new[] { "Chomp Timer", "Can Struggle Timer", "Weight Force" }) {
                    own.FindFsmFloat(timer).Value = _had.FindFsmFloat(timer).Value;
                }

                own.FindFsmBool("Grabbing Hero").Value = true;
                Harmless(original);
                original.SetState(FlyGrab.Rest);
                Done();
                break;
            case FlyGrab.Next.Frees:
                Free(hero, _refused ? "the room's game has no such fly" : runs ? "its hero leaves" : "its copy went");
                break;
        }
    }

    /// <summary>Lets this game's hero go as the copy's own Ungrab does, by the game's way out of any grab.</summary>
    private static void Free(HeroController? hero, string why) {
        Debug.Log($"[BossRule] Gloomfly {_id}: this game's hero is let go, {why} ({_room})");
        if (hero && !hero!.cState.dead) FSMUtility.SendEventToGameObject(hero.gameObject, "HERO GRAB RELEASE FORCED");
        foreach (var step in Music) (step.snapshot.Value as AudioMixerSnapshot)?.TransitionTo(step.transitionTime.Value);
        if (_copy && _copy!.TryGetComponent<AudioSource>(out var loop)) loop.Stop();
        Done();
    }

    private static void Done() {
        if (_copy) _copy!.enabled = false;
        foreach (var step in Quiet) step.Enabled = true;
        Quiet.Clear();
        Music.Clear();
        (_copy, _holding, _had) = (null, false, null);
        Tell(_id, FlyGrab.Free, true);
    }

    private static void Tell(int id, string word, bool right, string? player = null) {
        if (_room != null && (player ?? HeroHides.Username?.Invoke()) is { Length: > 0 } name) {
            Send?.Invoke(_room, FlyGrab.Prefix + FlyGrab.Text(id, word, right, name));
        }
    }

    /// <summary>Another game in this room: a fly holds its hero, a step of that or its end, or there is no such fly.</summary>
    public static void Echo(string text) {
        if (FlyGrab.Parse(text) is not var (id, word, right, player) || !Catches()) return;
        if (word == FlyGrab.No) {
            if (_holding && id == _id && player == HeroHides.Username?.Invoke()) _refused = true;
            Held.Remove(id);
            return;
        }

        if (word == FlyGrab.Free) {
            Held.Remove(id);
            // the end of a hold is the fly's death, in the game that runs it
            if (EndShow(id) is { } fly && Alive(fly)) fly.SendEvent("ZERO HP");
            return;
        }

        if (!Held.TryGetValue(id, out var holds) && word != FlyGrab.Told[0]) return;  // a hold this game has refused
        if (holds != null && holds != player) return;
        Held[id] = player;
        if (SceneHost?.Invoke() != true) return;
        if (Shows.TryGetValue(id, out var shown)) {
            shown.Control.SetState(word);
            Turn(shown.Control, right);
            return;
        }

        var original = Flies().FirstOrDefault(f => f.Id == id).Original;
        Debug.Log($"[BossRule] Gloomfly {id} holds {player}, here from {(original ? original!.ActiveStateName : "no fly")}");
        if (!original || !Show(id, original!, word, player)) {
            Held.Remove(id);
            Tell(id, FlyGrab.No, true, player);
            return;
        }

        Turn(original!, right);
    }

    /// <summary>That player left this room or the game: a fly here that held it flies on.</summary>
    public static void Left(string player) {
        foreach (var id in Held.Where(h => h.Value == player).Select(h => h.Key).ToList()) {
            Held.Remove(id);
            if (EndShow(id) is { } fly && Alive(fly)) fly.SetState(FlyGrab.Away);
        }
    }

    /// <summary>This game left the session: its flies hold nobody else's hero.</summary>
    public static void Alone() {
        foreach (var player in Held.Values.Distinct().ToList()) Left(player);
    }

    /// <summary>The fly here goes into that state of a hold of that player's copy, with only what shows it on; its ways on are
    /// the clips' own ends.</summary>
    private static bool Show(int id, PlayMakerFSM control, string state, string player) {
        if (!FlyGrab.CanShow(Alive(control), control.ActiveStateName) || HeroHides.PlayerObject?.Invoke(player) is not { } held ||
            HeroController.SilentInstance is not { } hero || !hero) return false;
        var shown = new Shown { Control = control, Player = player };
        foreach (var part in control.FsmStates.Where(s => FlyGrab.Holds(s.Name))) {
            shown.Ways.Add((part, part.Transitions));
            part.Transitions = part.Transitions.Where(t => t.EventName == "FINISHED").ToArray();
            foreach (var step in part.Actions.Where(a => a.Enabled)) {
                var fields = step.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
                var onHero = fields.Select(f => f.GetValue(step)).OfType<FsmOwnerDefault>()
                    .Any(o => step.Fsm.GetOwnerDefaultTarget(o) == hero.gameObject);
                if (!FlyGrab.Shows(step.GetType().Name, onHero)) {
                    step.Enabled = false;
                    shown.Off.Add(step);
                    continue;
                }

                foreach (var field in fields.Where(f => f.FieldType == typeof(FsmGameObject))) {
                    if (field.GetValue(step) is not FsmGameObject aim || aim.Value != hero.gameObject) continue;
                    shown.Aimed.Add((step, field, aim));
                    field.SetValue(step, new FsmGameObject { Value = held });
                }
            }
        }

        Shows[id] = shown;
        Harmless(control);
        control.FsmVariables.FindFsmBool("Grabbing Hero").Value = false;  // its Die lets this game's own hero go
        control.SetState(state);
        return true;
    }

    /// <summary>The fly's own steps and ways back, as before the shown hold; that fly, or null when it showed none.</summary>
    private static PlayMakerFSM? EndShow(int id) {
        if (!Shows.Remove(id, out var shown)) return null;
        foreach (var step in shown.Off) step.Enabled = true;
        foreach (var (state, own) in shown.Ways) state.Transitions = own;
        foreach (var (step, field, own) in shown.Aimed) field.SetValue(step, own);
        return shown.Control;
    }

    private static void Turn(Component fly, bool right) {
        var scale = fly.transform.localScale;
        fly.transform.localScale = new Vector3(Mathf.Abs(scale.x) * (right ? 1f : -1f), scale.y, scale.z);
    }

    /// <summary>The last step of a told state of a copy's hold: one that left it sooner has told nothing.</summary>
    private class Tells : FsmStateAction {
        public Action? Do;

        public override void OnEnter() {
            Do?.Invoke();
            Finish();
        }
    }
}

/// <summary>On a Gloomfly copy's grab box: tells FlyGrabs what meets it, and keeps the fly on the hero it holds.</summary>
internal class FlyBox : MonoBehaviour {
    public PlayMakerFSM? Control;

    private void OnTriggerEnter2D(Collider2D other) {
        if (Control) FlyGrabs.Entered(Control!, other);
    }

    private void LateUpdate() {
        if (Control) FlyGrabs.Place(Control!);
    }
}
