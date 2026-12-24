using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7.1 looks, S20) A Mite Trap bites whole in every game. The game running the room holds its own hero in the trap: one
/// health at the grab, 0.6 s hidden in its jaws, one more as it lets go. In a game that follows, SSMP's copy of the trap
/// has its FSM off, so the copied snap only struck that game's hero once. Here that hero's own game runs the trap's two
/// hold steps (its Hero and Hero End Release states' sub-FSMs) on the copy, in place of the snap's hit, when the trap alone
/// would have caught it (MiteTraps.Catches); MiteTraps.Next ends the hold, whatever becomes of the trap. The game running
/// the room is told, and its trap plays the game's own clips of one shut on a hero, which SSMP then plays on every copy
/// (that player is hidden there, HeroHides).
/// </summary>
internal static class MiteTrapHold {
    public const string Prefix = "MiteHold:";
    private const string On = "1|", Off = "0|";
    private const string Jaws = "Snap Hero", JawsLoop = "Snap Hero Loop", Open = "Snapped";

    /// <summary>How far a trap's snap may have thrown it from the place it was stepped into.</summary>
    private const float Thrown = 5f;

    /// <summary>How long after the hero walked out of a trap a late snap may still be that step's.</summary>
    private const float WalkedOffS = 1f;

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private static TrackTriggerObjects? _trap;  // the copy this game's hero last stepped into
    private static string _scene = "", _word = "";
    private static float _in, _out;
    private static float? _heldAt;

    /// <summary>The traps shut on a hero here, with when to open one whose player never said it was let go.</summary>
    private static readonly Dictionary<tk2dSpriteAnimator, float> Shut = new();

    /// <summary>The switch mite_trap+hold's twin turns off: the copied snap strikes once, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Holds() => true;

    /// <summary>This game's hero stepped into its copy of a trap; word is the trap's, as MiteTrapFollow told it.</summary>
    public static void Entered(TrackTriggerObjects trap, string scene, string word) {
        if (_heldAt != null) return;
        (_trap, _scene, _word, _in, _out) = (trap, scene, word, Time.time, float.PositiveInfinity);
    }

    /// <summary>Every frame, out of a session too: a hold always ends.</summary>
    public static void Tick() {
        Draw();
        if (_heldAt is { } at) {
            var hero = HeroController.SilentInstance;
            if (!hero) {
                _heldAt = null;  // quit to the menu: the hero went with its room
                return;
            }

            var c = hero.cState;
            var next = MiteTraps.Next(Time.time - at, !_trap || !_trap!.gameObject.activeInHierarchy, c.dead || c.hazardDeath,
                c.transitioning || GameManager.SilentInstance?.sceneName != _scene);
            if (next != MiteTraps.Hold.Holds) End(hero, next);
        } else if (_trap) {
            TryHold(false);
        }
    }

    /// <summary>Harmony prefix on HeroController.TakeDamage: a copied snap that reaches the hero before Tick sees it holds
    /// the hero instead of striking it.</summary>
    public static bool TakeDamagePrefix(GameObject go) =>
        !go || !_trap || !go.transform.IsChildOf(_trap!.transform) || (_heldAt == null && !TryHold(true));

    private static bool TryHold(bool struck) {
        if (!Holds() || HeroController.SilentInstance is not { } hero || !hero) return false;
        var inside = _trap!.insideObjectsList.Any(o => o && o.transform.IsChildOf(hero.transform));
        if (!inside && _out > Time.time) _out = Time.time;
        if (Time.time - _out > WalkedOffS) {
            _trap = null;
            return false;
        }

        var snap = Enumerable.Range(1, 3).Select(n => _trap.transform.Find($"Damager {n}"))
            .FirstOrDefault(d => d && d.gameObject.activeInHierarchy);
        if (!snap) return false;
        var body = hero.GetComponent<Collider2D>().bounds;
        var touched = struck || snap!.GetComponents<Collider2D>().Any(b => {
            var off = b.bounds.center - body.center;  // in x and y: the two stand at different depths
            var reach = b.bounds.extents + body.extents;
            return Mathf.Abs(off.x) <= reach.x && Mathf.Abs(off.y) <= reach.y;
        });
        if (!MiteTraps.Catches(inside, _out - _in, Time.time - _out, touched)) return false;
        Run(_trap, "Hero");
        // the grab looks for itself whether the hero can be held (a parry, a bell bind, just hurt): held, it is hidden
        if (hero.GetComponent<MeshRenderer>().enabled) {
            _trap = null;
            return false;
        }

        _heldAt = Time.time;
        Debug.Log($"[BossRule] Mite Trap holds this game's hero: {_word} ({_scene})");
        Send?.Invoke(_scene, Prefix + On + _word);
        return true;
    }

    private static void End(HeroController hero, MiteTraps.Hold how) {
        var trap = _trap;
        (_heldAt, _trap) = (null, null);  // the release bites through TakeDamage too
        Debug.Log($"[BossRule] Mite Trap's hold {how.ToString().ToLowerInvariant()}: {_word} ({_scene})");
        Send?.Invoke(_scene, Prefix + Off + _word);
        if (how == MiteTraps.Hold.Releases) {
            var point = trap!.transform.Find("Grab Point").position;
            hero.transform.position = new Vector3(point.x, point.y, hero.transform.position.z);
            Run(trap, "Hero End Release");
        } else if (!hero.cState.dead) {  // a death respawns her with everything back
            FSMUtility.SendEventToGameObject(hero.gameObject, "HERO GRAB RELEASE FORCED");  // the game's own way out of any grab
        }
    }

    /// <summary>Runs the sub-FSM of that state of the copy's own Control, which is off: the action itself would end the
    /// state it stands in.</summary>
    private static void Run(TrackTriggerObjects trap, string state) {
        var control = trap.GetComponents<PlayMakerFSM>().First(f => f.FsmName == "Control");
        var action = control.FsmStates.First(s => s.Name == state).Actions.OfType<RunFSM>().First();
        var field = Traverse.Create(action).Field<Fsm>("runFsm");
        if (field.Value == null) action.Awake();
        action.fsmTemplateControl.UpdateValues();
        action.fsmTemplateControl.ApplyOverrides(field.Value);
        field.Value!.OnEnable();
        if (!field.Value.Started) field.Value.Start();
    }

    /// <summary>The game running the room: its trap shut on another player, or opened again.</summary>
    public static void Echo(string text) {
        if (!Holds() || MiteTraps.Parse(text.Substring(On.Length)) is not var (x, y, path)) return;
        var name = path.Substring(path.LastIndexOf('/') + 1);
        var trap = (from i in Enumerable.Range(0, SceneManager.sceneCount)
            let s = SceneManager.GetSceneAt(i)
            where s.isLoaded && s.name != "DontDestroyOnLoad"
            from root in s.GetRootGameObjects()
            from t in root.GetComponentsInChildren<TrackTriggerObjects>()
            where t.name == name && t.gameObject.activeInHierarchy  // SSMP's own copy, hidden here, is found too
            let off = ((Vector2) t.transform.position - new Vector2(x, y)).magnitude
            where off <= Thrown
            orderby off
            select t).FirstOrDefault();
        if (!trap) return;
        var animator = trap!.GetComponent<tk2dSpriteAnimator>();
        if (text.StartsWith(On, StringComparison.Ordinal)) Shut[animator] = Time.time + 1.5f;
        else OpenUp(animator);
    }

    private static void OpenUp(tk2dSpriteAnimator animator) {
        if (Shut.Remove(animator)) animator.Play(Open);
    }

    /// <summary>Every frame: a trap shut on a hero shows it, over the plain snap the room's game plays.</summary>
    private static void Draw() {
        foreach (var (animator, until) in Shut.ToList()) {
            if (!animator) Shut.Remove(animator!);
            else if (Time.time >= until) OpenUp(animator);
            else if (animator.CurrentClip?.name is not (Jaws or JawsLoop)) animator.Play(Jaws);
            else if (!animator.Playing) animator.Play(JawsLoop);
        }
    }
}
