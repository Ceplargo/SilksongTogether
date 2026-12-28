using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.4 enemies A, 3c A; a report of 2026-11-11) A game's
/// own hero hidden is hidden in the other games too. The Widow's Hornet Dash turns the binder's own hero's mesh renderer
/// off (SetMeshRenderer Hero) while her sprite and a Hornet Dummy draw the bind; SSMP keeps a hero-aimed action in its own
/// game (it would hide the other player's hero), so the binder's copy in the other game stood idle in mid-air for 24 s
/// (probe_widow_end, 2026-11-20). Each game tells the room when its own hero's renderer turns off or on (on a change only,
/// never in a scene change, <see cref="HeroHide"/>); the others set that player's copy's renderer the same, and show it
/// again when that player changes room or leaves, or the follow is off. A player who comes into the room gets a hidden
/// hero's state. (0.7.2) The Slab Jailer's spit hides a hero too, and draws it in that player's game alone: the room isn't
/// told while it holds the hero, nor is a player who comes in, so the copy stays drawn (NOTES 3366, 3367); (0.7.3) by the
/// glob's own picture of it (<see cref="SpitPictures"/>).
/// </summary>
internal static class HeroHides {
    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>This game's player's name; set by the client add-on.</summary>
    public static Func<string?>? Username;

    /// <summary>The copy of the player of that name in this room, or null; set by the client add-on.</summary>
    public static Func<string, GameObject?>? PlayerObject;

    private static bool? _last;
    private static int _seq;
    private static string? _room;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;

    private static HeroController? _hero;
    private static MeshRenderer? _renderer;
    private static readonly HiddenCopies Copies = new();

    /// <summary>Every frame: this game's own hero's renderer, told to the room as HeroHide says.</summary>
    public static void Tick() {
        if (!Follows() && Copies.Count > 0) ShowAll();
        var scene = GameManager.SilentInstance?.sceneName;
        var hero = HeroController.SilentInstance;
        if (scene == null || hero == null) return;
        if (scene != _room) {
            _room = scene;
            _last = null;
        }

        if (hero != _hero) {
            _hero = hero;
            _renderer = hero.GetComponent<MeshRenderer>();
        }

        if (_renderer == null) return;
        // asked each frame, not once: his catch can take a held hero over, hidden from one frame to the next
        var inSpit = !_renderer.enabled && InSpit();
        SpitPictures.Own(scene, inSpit ? _glob : null);
        var shown = _renderer.enabled || inSpit;
        var transitioning = hero.cState.transitioning || GameManager.SilentInstance!.IsInSceneTransition;
        if (!HeroHide.Sends(shown, _last, transitioning)) return;
        _last = shown;
        Tell(scene, shown);
    }

    /// <summary>The Huge Gull's globs and a large gull's (0.7.3).</summary>
    public const string GullGlob = "Bay Gull Glob";

    private static PlayMakerFSM? _glob;

    /// <summary>Whether a glob of the Slab Jailer's spit holds this game's hero. Asked only while the hero is hidden. Not
    /// inlined: spit_held's twin skips it, which gives false (the copy hidden with the hero, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool InSpit() {
        if (Holds(_glob)) return true;
        _glob = null;
        foreach (var fsm in PlayMakerFSM.FsmList) {
            if (!Holds(fsm)) continue;
            _glob = fsm;
            return true;
        }

        return false;
    }

    // the name last: reading it allocates, and this looks at every active FSM each frame of a hide
    private static bool Holds(PlayMakerFSM? fsm) =>
        fsm != null && fsm.isActiveAndEnabled &&
        (HeroHide.SpitHolds(fsm.ActiveStateName) && fsm.name.StartsWith("Slab Fly Glob") || InGull(fsm));

    /// <summary>(0.7.3, NOTES 3796) Whether a gull's glob has caught this game's hero: its own bool says so, as a free glob has
    /// the same states. Not inlined: glob_held's twin skips it (the copy hidden with the hero, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool InGull(PlayMakerFSM fsm) =>
        fsm.FsmName == "Control" && fsm.FsmVariables.FindFsmBool("Hero Caught") is { Value: true } &&
        fsm.name.StartsWith(GullGlob);

    /// <summary>A player came into this room: it gets this game's hero's state if hidden.</summary>
    public static void Joined() {
        if (_last == false && _room != null) Tell(_room, false);
        SpitPictures.Joined();
    }

    /// <summary>(0.5.1) That player's copy came into this room: drawn, as <see cref="HiddenCopies.Entered"/> says. Not
    /// inlined: copy_pool's twin skips it (a pooled copy recycled hidden comes back hidden, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Entered(string name) {
        SpitPictures.Left(name);  // (0.7.3) this room loaded again under its own name with a picture up
        Draw(name, Copies.Entered(name));
    }

    /// <summary>That player left this room or the game: its copy, if hidden, shows again.</summary>
    public static void Left(string name) {
        if (Copies.Left(name)) Draw(name, true);
        SpitPictures.Left(name);
    }

    /// <summary>Another game's hero shown or hidden: its copy here the same, unless an older word.</summary>
    public static void Echo(string text) {
        if (!Follows() || Copies.Heard(text) is not var (name, shown)) return;
        if (Draw(name, shown)) Copies.Set(name, shown);
    }

    /// <summary>Not inlined: widow_bind's twin skips it, which gives false (a copy drawn while its hero hides, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    private static void Tell(string scene, bool shown) {
        var name = Username?.Invoke();
        if (string.IsNullOrEmpty(name)) return;
        _seq++;
        if (!shown) Debug.Log($"[BossRule] This game's hero is hidden: the room told ({scene})");
        Send?.Invoke(scene, HeroHide.Prefix + HeroHide.Message(name!, shown, _seq));
    }

    private static void ShowAll() {
        foreach (var name in Copies.Names()) Left(name);
    }

    /// <summary>(0.7.3) Whether that player's copy is hidden here with its hero.</summary>
    public static bool Hides(string name) => Copies.Hides(name);

    /// <summary>(0.7.3) That player's copy drawn as it now should be: SpitPictures draws it by a picture, or no longer.</summary>
    public static void Redraw(string name) => Draw(name, !Copies.Hides(name));

    /// <summary>That player's copy in this room drawn or not; false when there is none.</summary>
    private static bool Draw(string name, bool shown) {
        var copy = PlayerObject?.Invoke(name);
        if (copy == null || !copy.TryGetComponent<MeshRenderer>(out var renderer)) return false;
        renderer.enabled = shown && !SpitPictures.Draws(name);
        return true;
    }
}
