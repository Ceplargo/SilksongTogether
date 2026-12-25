using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRule;

/// <summary>
/// (0.7 hits) The Widow's Ground Pins (Belltown_Shrine) break when and where the scene host's do. Each game breaks its
/// own as her ground bells' spikes come up across them (BreakableBreaker.OnTriggerEnter2D, a scene object's, which SSMP
/// never sends). In the scene host's game, whose holders rise by their own triggers, a holder's spikes once sat at their
/// up pose for one physics step as it rose and broke Ground Pin (6) 1.9 s before the friend's, whose holder rises with
/// the scene host's and showed no such step (the sweeps 2026-12-11_092610 and _134959; why only there is not forced).
/// So the scene host's game tells the room each pin that breaks, and a following game breaks that pin too
/// (Breakable.BreakSelf, the break its own spikes would give it). A break that comes to a pin already broken does
/// nothing (BreakSelf). A player who comes into the room is told the pins broken there.
/// </summary>
internal static class GroundPins {
    public const string Prefix = "Ground Pin: ";
    private const string Scene = "Belltown_Shrine";
    private static readonly PinBreaks Breaks = new();

    /// <summary>Sends a pin's break to the room's other players; set by the client add-on.</summary>
    public static Action<string>? Send;

    /// <summary>Whether this game is in a session and not the scene host; set by the client add-on.</summary>
    public static Func<bool>? NotSceneHost;

    private static List<(Breakable Pin, string Path)> _pins = [];
    private static string? _room;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;

    private static float _nextLook;

    /// <summary>Once per frame: the scene host's game tells the room each pin that broke; a following game breaks the
    /// pins the scene host's broke.</summary>
    public static void Tick() {
        if (Room() != Scene) return;
        // the room's objects load a moment after its name changes
        if (_pins.Count == 0 && Time.unscaledTime >= _nextLook && Breaks.Looks()) {
            _nextLook = Time.unscaledTime + 0.5f;
            _pins = RoomScan.All<Breakable>(true)
                .Where(b => b.name.StartsWith("Ground Pin"))
                .Select(b => (b, PathOf(b.transform))).ToList();
        }

        var follows = Follows();
        foreach (var (pin, path) in _pins) {
            if (pin == null) continue;
            if (Breaks.Due(path, pin.IsBroken, follows)) {
                pin.BreakSelf();
                Debug.Log($"[BossRule] Ground Pin break applied: {path}");
            }

            if (!Breaks.Sends(path, pin.IsBroken, follows)) continue;
            Debug.Log($"[BossRule] Ground Pin break sent: {path}");
            Send?.Invoke(Prefix + path);
        }
    }

    /// <summary>The scene host's game broke that pin: this game's breaks too, at its next Tick.</summary>
    public static void Echo(string path) {
        Room();  // the message can come before this frame's Tick saw the new room
        if (!Follows()) return;
        Breaks.Told(path);
        Debug.Log($"[BossRule] Ground Pin break received: {path}");
    }

    /// <summary>A player came into this game's room: the scene host's game tells it the pins broken here.</summary>
    public static void Joined() {
        if (Room() != Scene || Follows()) return;
        foreach (var (pin, path) in _pins) {
            if (pin != null && pin.IsBroken) Send?.Invoke(Prefix + path);
        }
    }

    /// <summary>Whether this game's pins follow the scene host's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch
    public static bool Follows() => NotSceneHost?.Invoke() == true;

    private static string? Room() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene == _room) return scene;
        _room = scene;
        _pins = [];
        Breaks.Clear();
        return scene;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
