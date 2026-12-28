using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3791) A Clam Goomba holds any player its charge meets (ClamGrab). In a game that follows the room, SSMP's
/// copy charges with its mouth's collider on and its Control off. When that game's own hero enters the mouth, the clam's own
/// grab and throw run on that hero there (MiteTrapHold.Run), and it stays in the copy's mouth meanwhile. The room is told, and
/// the game running it takes its clam through its hold with the steps on "Hero" off, which SSMP shows on every copy; so the
/// room's clam needs no word of the end. One taken over mid-hold spits (SSMP's TakeoverStates.AfterCatch).
/// </summary>
internal static class ClamGrabs {
    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game runs the room; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private static float _nextLook;

    // this game's own hero, in a copy's mouth
    private static PlayMakerFSM? _copy;
    private static bool _holding, _chewed;
    private static float _heldAt, _chewS;
    private static string _scene = "", _name = "";

    /// <summary>The steps switched off on a clam that shows another player's hold.</summary>
    private static readonly Dictionary<PlayMakerFSM, List<FsmStateAction>> Showing = [];

    /// <summary>The switch clam_grab's twin turns off (a skipped bool method returns false): only the hero of the game that
    /// runs the room is held.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Catches() => true;

    /// <summary>Every frame, out of a session too: a hold always ends.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (_holding) Follow(scene);
        if (!ClamGrab.HasClams(scene)) {
            Showing.Clear();  // their room is gone
            return;
        }

        foreach (var (clam, steps) in Showing.ToList()) {
            if (clam && ClamGrab.Holds(clam.ActiveStateName)) continue;
            foreach (var step in steps) step.Enabled = true;
            Showing.Remove(clam);
        }

        if (Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 0.5f;
        foreach (var copy in Clams().Where(f => f.name.EndsWith("(Clone)", StringComparison.Ordinal))) {
            if (copy.transform.Find(ClamGrab.Mouth) is { } mouth && !mouth.GetComponent<ClamMouth>())
                mouth.gameObject.AddComponent<ClamMouth>().Control = copy;
        }
    }

    private static IEnumerable<PlayMakerFSM> Clams() =>
        RoomScan.All<PlayMakerFSM>(true).Where(f => f.FsmName == "Control" && ClamGrab.Clam(f.name) != null);

    /// <summary>A body went into a copy's mouth: this game's own hero is held there and then, as the clam's Detect Grab does in
    /// the game running it.</summary>
    internal static void Entered(PlayMakerFSM copy, Collider2D other) {
        if (_holding || !other.CompareTag("HeroBox") || HeroController.SilentInstance is not { } hero || !hero ||
            !other.transform.IsChildOf(hero.transform) || SceneHost?.Invoke() == true || !Catches() ||
            GameManager.SilentInstance?.sceneName is not { } scene) return;
        var c = hero.cState;
        if (!hero.CanBeGrabbed(true) || !JailerCatch.Takes(c.dead, c.hazardDeath, c.hazardRespawning, c.transitioning)) return;
        MiteTrapHold.Run(copy, ClamGrab.First);
        if (hero.GetComponent<MeshRenderer>().enabled) return;  // the grab looks for itself too (a bell bind): held, it is hidden
        var animator = copy.GetComponent<tk2dSpriteAnimator>();
        (_copy, _holding, _chewed, _heldAt, _scene) = (copy, true, false, Time.time, scene);
        _chewS = animator.GetClipByName("Chomp Hornet")?.Duration ?? 0f;
        hero.BlockSceneTransition = true;
        _name = ClamGrab.Clam(copy.name)!;
        Debug.Log($"[BossRule] {_name} holds this game's hero at {hero.transform.position}, it at {copy.transform.position}, chews {_chewS:0.00} s ({scene})");
        Send?.Invoke(scene, ClamGrab.Prefix + _name);
    }

    private static void Follow(string? scene) {
        var hero = HeroController.SilentInstance;
        if (!hero) {
            _holding = false;  // quit to the menu: the hero went with its room
            return;
        }

        var gone = !_copy || !_copy!.gameObject.activeInHierarchy;
        // the game that ran the room has left it: this one's own clam goes on, spitting
        var own = gone && SceneHost?.Invoke() == true
            ? Clams().FirstOrDefault(f => f.name == _name && f.isActiveAndEnabled && !f.GetComponent<HealthManager>().isDead) : null;
        var chews = !gone && ClamGrab.Chews(_copy!.GetComponent<tk2dSpriteAnimator>().CurrentClip?.name);
        _chewed |= chews;
        var c = hero!.cState;
        var next = ClamGrab.Step(gone, own, c.dead || c.hazardDeath || Spectate.Watching, c.transitioning || scene != _scene,
            _chewed, chews, Time.time - _heldAt, _chewS);
        if (!gone && next != ClamGrab.Next.Frees) {
            var mouth = _copy!.transform.Find(ClamGrab.Point).position;
            hero.transform.position = new Vector3(mouth.x, mouth.y, hero.transform.position.z);
        }

        if (next == ClamGrab.Next.Holds) return;
        Debug.Log($"[BossRule] The clam's hold {next.ToString().ToLowerInvariant()} after {Time.time - _heldAt:0.00} s, chewed {_chewed}, copy gone {gone} ({_scene})");
        _holding = false;
        hero.BlockSceneTransition = false;
        if (next == ClamGrab.Next.Throws) MiteTrapHold.Run(own ? own! : _copy!, ClamGrab.Throw);
        else if (!c.dead) FSMUtility.SendEventToGameObject(hero.gameObject, "HERO GRAB RELEASE FORCED");  // the game's own way out of any grab
    }

    /// <summary>Another player is in that clam's mouth: the one here shows it, if this game runs it.</summary>
    public static void Echo(string name) {
        if (!Catches()) return;
        var clam = Clams().FirstOrDefault(f => f.name == name);
        var alive = clam && clam!.isActiveAndEnabled && !clam.GetComponent<HealthManager>().isDead;
        var shows = ClamGrab.Shows(SceneHost?.Invoke() == true, alive, alive ? clam!.ActiveStateName : null);
        Debug.Log($"[BossRule] {name} holds another player, here from {(clam ? clam!.ActiveStateName : "no clam")}: {(shows ? "shown" : "not shown")}");
        if (!shows) return;
        var off = clam!.FsmStates.Where(s => ClamGrab.Holds(s.Name)).SelectMany(s => s.Actions)
            .Where(a => a.Enabled && ClamGrab.ActsOnHero(a.GetType().Name)).ToList();
        foreach (var step in off) step.Enabled = false;
        Showing[clam] = off;
        clam.SetState(ClamGrab.First);
    }
}

/// <summary>On a clam copy's mouth: tells ClamGrabs what enters it.</summary>
internal class ClamMouth : MonoBehaviour {
    public PlayMakerFSM? Control;

    private void OnTriggerEnter2D(Collider2D other) {
        if (Control) ClamGrabs.Entered(Control!, other);
    }
}
