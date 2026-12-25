using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 World, K4) The game side of <see cref="LilyTraps"/>: in its rooms a game that is not the scene host asks for
/// the pads that bite in the scene host's game, and makes the same ones bite, each pad once nobody is on it. A pad reads
/// Is Enemy as a hero lands; its Reappear Range (a bitten pad waits below for a clear place) is on for a biting one only.
/// A game that becomes the scene host with a pad still to switch switches it all the same, and tells those pads.
/// </summary>
internal static class LilyTrapFollow {
    public const string Prefix = LilyTraps.Prefix;
    private const string Control = "Control", IsEnemy = "Is Enemy", ReappearRange = "Reappear Range";
    private const float AskEvery = 0.5f;

    /// <summary>Sends a room word to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game is its room's scene host; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    private static string? _scene;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    private static List<PlayMakerFSM> _pads = new();
    private static HashSet<string>? _wanted;  // the scene host's biting pads, kept until each pad here agrees
    private static float _next;

    /// <summary>Every frame: in a followed room, asks until the scene host's pads came, then switches each clear pad.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            _pads = new();
            _wanted = null;
            _next = 0f;
        }

        if (scene == null || Array.IndexOf(LilyTraps.Rooms, scene) < 0 || !Follows()) return;
        if (_wanted == null) {
            if (SceneHost?.Invoke() != false) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + AskEvery;
            Send?.Invoke(scene, Prefix + LilyTraps.Ask);
            return;
        }

        foreach (var pad in Pads()) {
            var bites = pad.FsmVariables.GetFsmBool(IsEnemy);
            var want = _wanted.Contains(PathOf(pad.transform));
            if (bites.Value == want || !LilyTraps.Clear(pad.ActiveStateName)) continue;
            bites.Value = want;
            if (pad.FsmVariables.GetFsmGameObject(ReappearRange).Value is { } range) range.SetActive(want);
            Debug.Log($"[BossRule] Lily pad by the scene host: {PathOf(pad.transform)} {(want ? "bites" : "is safe")}");
        }
    }

    /// <summary>The scene host's biting pads, or another game's ask for them.</summary>
    public static void Echo(string word) {
        if (GameManager.SilentInstance?.sceneName is not { } scene || scene != _scene) return;
        var host = SceneHost?.Invoke() == true;
        if (LilyTraps.Parse(word) is { } wanted) {
            if (!host) _wanted = wanted;
            return;
        }

        // asked before this game's own setters picked: the next ask is answered
        if (!host || Pads().Count == 0 || Pads().Any(p => p.ActiveStateName is "" or "Init" or "Enemy Activation")) return;
        Send?.Invoke(scene, Prefix + LilyTraps.Word(_wanted ?? Pads()
            .Where(p => p.FsmVariables.GetFsmBool(IsEnemy).Value).Select(p => PathOf(p.transform))));
    }

    private static List<PlayMakerFSM> Pads() {
        if (_pads.Count == 0 || _pads[0] == null) {
            _pads = RoomScan.All<PlayMakerFSM>()
                .Where(f => f.FsmName == Control && f.FsmVariables.FindFsmBool(IsEnemy) != null).ToList();
        }

        return _pads;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    /// <summary>Whether the follow is on. Not inlined: lily_traps' twin skips it (it then reads false), so each game
    /// keeps its own picks.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
