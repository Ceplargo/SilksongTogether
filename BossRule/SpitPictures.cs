using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3764) The game side of <see cref="SpitPicture"/>. A glob of the Slab flies' spit hides the hero it holds and
/// draws it itself, crouched in goo, in that player's game alone; the others drew the plain copy, idle and clean
/// (<see cref="HeroHides"/>). Now that game tells the room of each step, and the others draw the same picture on the
/// player's copy in place of the plain one: the glob's Hero Sprite and its goo particles alone, so with nothing solid, no
/// script and nothing that hurts or holds. It ends as the player gets free, is hidden by something else, goes down, leaves
/// the room or the game, or this game does. (0.7.3, NOTES 3796) A glob of the Huge Gull's or a large gull's the same: it
/// draws the hero it has caught by its own sprite, tumbling, so its turn goes with the word.
/// </summary>
internal static class SpitPictures {
    private const string Picture = "Spit Look";

    /// <summary>A kind of glob: its name, its child that draws the hero, and the goo it flings as it hits and at each shake.</summary>
    private sealed record Kind(string Glob, string Sprite, Dictionary<string, string> Goo) {
        /// <summary>A glob of it in this game to make a picture of; looked for once a game.</summary>
        public GameObject? Source;
    }

    private static readonly Kind
        Flies = new("Slab Fly Glob", "Hero Sprite", new() { [SpitPicture.Hit] = "Pt HeroHit", [SpitPicture.Shake] = "Pt Shake" }),
        Gulls = new(HeroHides.GullGlob, "Sprite", new() { [SpitPicture.GullHit] = "Pt HeroHit", [SpitPicture.GullShake] = "Pt Wobble" });

    private sealed record Drawn(GameObject Copy, GameObject Root, tk2dSpriteAnimator Animator, Kind Kind) {
        public string Look = SpitPicture.Free;
    }

    private static string? _room;

    // this game's own hero
    private static PlayMakerFSM? _glob;
    private static string _look = SpitPicture.Free, _told = SpitPicture.Free, _clip = "", _turn = "";
    private static int _seq;

    // the others
    private static readonly Dictionary<string, Drawn> Shown = new();
    private static readonly Dictionary<string, int> Kept = new();

    /// <summary>The switch spit_held+look's twin turns off (a skipped bool method returns false): a stuck player's plain copy
    /// is drawn, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shows() => true;

    /// <summary>Whether that player's copy is drawn by its picture here, so not by its own renderer.</summary>
    public static bool Draws(string name) => Shown.ContainsKey(name);

    /// <summary>Every frame of a session, by HeroHides: the glob that holds this game's hero now, or null.</summary>
    public static void Own(string scene, PlayMakerFSM? glob) {
        Room(scene);
        foreach (var drawn in Shown.Values) {
            if (SpitPicture.Spins(drawn.Look) && drawn.Animator)
                drawn.Animator.transform.Rotate(0f, 0f, SpitPicture.SpinS * Time.deltaTime, Space.Self);
        }

        var gull = glob && glob!.name.StartsWith(HeroHides.GullGlob, StringComparison.Ordinal);
        var look = gull ? SpitPicture.GullLook(glob!.ActiveStateName, true, _look) : SpitPicture.Look(glob ? glob!.ActiveStateName : null);
        var tells = SpitPicture.Tells(look, _look, glob != _glob);
        (_look, _glob) = (look, glob);
        if (!tells) return;
        _told = look;
        var sprite = glob ? glob!.transform.Find((gull ? Gulls : Flies).Sprite) : null;
        _clip = gull ? SpitPicture.GullClip(look)
            : sprite && sprite!.TryGetComponent<tk2dSpriteAnimator>(out var animator) ? animator.CurrentClip?.name ?? "" : "";
        _turn = gull && sprite && HeroController.SilentInstance is { } hero
            ? SpitPicture.Turn(sprite!.localEulerAngles.z, glob!.transform.lossyScale.x * hero.transform.lossyScale.x < 0f) : "";
        Tell(scene);
    }

    /// <summary>A player came into this room: it gets this game's own hero's picture.</summary>
    public static void Joined() {
        if (_told != SpitPicture.Free && _room != null) Tell(_room);
    }

    private static void Tell(string scene) {
        if (HeroHides.Username?.Invoke() is { Length: > 0 } me)
            HeroHides.Send?.Invoke(scene, SpitPicture.Prefix + SpitPicture.Word(_told, _clip, _turn, ++_seq, me));
    }

    /// <summary>Another player's spit there: its picture here the same, unless an older word.</summary>
    public static void Echo(string scene, string word) {
        if (GameManager.SilentInstance?.sceneName != scene || !Shows() || SpitPicture.Parse(word) is not var (look, clip, turn, seq, name) ||
            !HeroHide.Newer(seq, Kept.TryGetValue(name, out var had) ? had : null)) return;
        Room(scene);
        Kept[name] = seq;
        if (look == SpitPicture.Free) End(name);
        else Show(name, look, clip, SpitPicture.Turned(turn));
    }

    /// <summary>That player left this room or the game: a player who comes back counts from its own next.</summary>
    public static void Left(string name) {
        Kept.Remove(name);
        End(name);
    }

    /// <summary>This game changes room or loses its session: SSMP takes the copies back, to hand them out again.</summary>
    public static void Clear() {
        foreach (var name in Shown.Keys.ToList()) End(name);
        Kept.Clear();
        (_room, _glob, _look, _told) = (null, null, SpitPicture.Free, SpitPicture.Free);
    }

    private static void Room(string scene) {
        if (scene == _room) return;
        Clear();
        _room = scene;
    }

    private static void Show(string name, string look, string clip, (float Angle, bool Flipped)? turn) {
        var copy = HeroHides.PlayerObject?.Invoke(name);
        var kind = turn == null ? Flies : Gulls;
        if (Shown.TryGetValue(name, out var drawn) && (!drawn.Root || drawn.Copy != copy || drawn.Kind != kind)) {
            End(name);
            drawn = null;
        }

        if (!copy || (drawn ??= Make(copy!, kind)) == null) return;
        if (drawn.Animator.GetClipByName(clip) is not { } found) {
            Debug.Log($"[BossRule] Spit: no clip {clip} here for {name}, who stays as drawn");
            if (!Shown.ContainsKey(name)) UnityEngine.Object.Destroy(drawn.Root);
            return;
        }

        if (!Shown.ContainsKey(name)) {
            Shown[name] = drawn;
            HeroHides.Redraw(name);
            Debug.Log($"[BossRule] Spit: {name} is stuck in it here ({_room})");
        }

        drawn.Look = look;
        if (turn is var (angle, flipped)) {
            drawn.Root.transform.localScale = new Vector3(flipped ? -1f : 1f, 1f, 1f);
            drawn.Animator.transform.localEulerAngles = new Vector3(0f, 0f, angle);
        }

        drawn.Animator.Play(found, 0f, found.fps);
        if (kind.Goo.TryGetValue(look, out var goo) && drawn.Root.transform.Find(goo) is { } spray && spray.TryGetComponent<ParticleSystem>(out var particles))
            particles.Play();
    }

    private static void End(string name) {
        if (!Shown.TryGetValue(name, out var drawn)) return;
        Shown.Remove(name);
        if (drawn.Root) UnityEngine.Object.Destroy(drawn.Root);
        // by the copy itself: SSMP may have taken it from the player already
        if (drawn.Copy && drawn.Copy.TryGetComponent<MeshRenderer>(out var renderer)) renderer.enabled = !HeroHides.Hides(name);
    }

    /// <summary>The picture, made of a glob's own parts, on that player's copy: the glob sits at its hero's place and size.</summary>
    private static Drawn? Make(GameObject copy, Kind kind) {
        // the pool's globs too: a room with these flies or gulls has some from its load on
        if (!kind.Source) kind.Source = UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(f => f.name.StartsWith(kind.Glob, StringComparison.Ordinal) && f.transform.Find(kind.Sprite))?.gameObject;
        if (!kind.Source) return null;
        var root = new GameObject(Picture);
        root.SetActive(false);  // no part's script wakes before it is taken off
        root.transform.SetParent(copy.transform, false);
        foreach (var part in kind.Goo.Values.Append(kind.Sprite)) {
            if (kind.Source!.transform.Find(part) is not { } own) continue;
            var made = UnityEngine.Object.Instantiate(own.gameObject, root.transform, false);
            made.name = part;
            foreach (var script in made.GetComponentsInChildren<Component>(true)) {
                if (script is not (null or Transform or Renderer or MeshFilter or ParticleSystem or tk2dBaseSprite or tk2dSpriteAnimator))
                    UnityEngine.Object.DestroyImmediate(script);
            }

            foreach (var system in made.GetComponentsInChildren<ParticleSystem>(true)) {
                var main = system.main;
                main.playOnAwake = false;
            }

            if (part == Gulls.Sprite) made.transform.localPosition = Vector3.zero;  // a gull's glob moves it as it lands
            made.SetActive(true);
        }

        if (root.transform.Find(kind.Sprite)?.GetComponent<tk2dSpriteAnimator>() is not { } animator) {
            UnityEngine.Object.Destroy(root);
            return null;
        }

        root.SetActive(true);
        return new Drawn(copy, root, animator, kind);
    }
}
