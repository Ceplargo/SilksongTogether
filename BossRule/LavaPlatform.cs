using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 looks, S19; known differences, 2026-12-17) The Lava Challenge's platform that comes up for about 2.7 s under a
/// hero back from the lava comes up in that hero's game only, so every other player saw them stand on nothing. Solid in
/// the other games it would lift, push or drop a player there into the lava, so they get a picture of it: a copy of their
/// own platform with its colliders destroyed (its FSM switches them on again, so switched off is not enough), which plays
/// the platform's own rise and drop once and goes. It goes at once when the platform does (its hero hurt again) or when
/// its player leaves.
/// </summary>
internal static class LavaPlatform {
    public const string Prefix = "LavaPlat:";
    private const string Picture = "Lava Plat Picture";
    private const float LookEvery = 0.25f;

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private static PlayMakerFSM? _plat;
    private static float _nextLook;
    private static string? _was;

    // by the player whose platform it shows; Rising: its FSM has still to reach Away from its own Init
    private static readonly Dictionary<string, (PlayMakerFSM Fsm, bool Rising)> Pictures = new();

    /// <summary>Once per frame in a session: this game's platform told to the room, and the pictures played.</summary>
    public static void Tick() {
        var room = GameManager.SilentInstance?.sceneName;
        if (room != LavaDoor.Scene) {
            _plat = null;
            _was = null;
            Pictures.Clear();  // they went with the room
            return;
        }

        Play();
        if (_plat == null) {
            _was = null;
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + LookEvery;
            _plat = Find();
            if (_plat == null) return;
        }

        var now = _plat.ActiveStateName;
        if (LavaPicture.Change(_was, now) is { } up && HeroHides.Username?.Invoke() is { } me) {
            Send?.Invoke(room, Prefix + LavaPicture.Word(me, up));
        }
        _was = now;
    }

    /// <summary>Another game's platform came up or went early.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // lava_picture's twin skips it
    public static void Echo(string word) {
        if (LavaPicture.Parse(word) is not { } w) return;
        Left(w.Player);
        if (!w.Up || (_plat ??= Find()) is not { } plat || !plat) return;
        var copy = UnityEngine.Object.Instantiate(plat.gameObject, plat.transform.parent);
        copy.name = Picture;
        var fsm = copy.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == LavaPicture.Fsm);
        if (fsm == null || (TakesSolids() && !TakeSolids(copy))) {
            Debug.LogError("[BossRule] No picture of the lava platform: a collider would not go");
            UnityEngine.Object.DestroyImmediate(copy);
            return;
        }

        fsm.Fsm.GlobalTransitions = [];  // its own hero's lava death is the platform's, not the picture's
        Pictures[w.Player] = (fsm, true);
        Debug.Log($"[BossRule] Lava platform by the room: {w.Player}'s, a picture");
    }

    /// <summary>That player's picture, if any, goes: their platform went, or they left.</summary>
    public static void Left(string player) {
        if (Pictures.TryGetValue(player, out var picture) && picture.Fsm) {
            UnityEngine.Object.Destroy(picture.Fsm.gameObject);
        }
        Pictures.Remove(player);
    }

    private static void Play() {
        foreach (var (player, (fsm, rising)) in Pictures.ToArray()) {
            if (!fsm) Pictures.Remove(player);
            else if (fsm.ActiveStateName != LavaPicture.Away) continue;
            else if (!rising) Left(player);
            else if (_plat != null) {
                // the copy's Init read its sprite's place wherever the original's was then, 5 lower while away
                const string place = "Sprite World Pos";
                fsm.FsmVariables.GetFsmVector3(place).Value = _plat.FsmVariables.GetFsmVector3(place).Value;
                Pictures[player] = (fsm, false);
                fsm.SetState(LavaPicture.Appear);
            }
        }
    }

    /// <summary>Destroys every collider of the picture; whether none is left.</summary>
    private static bool TakeSolids(GameObject copy) {
        foreach (var solid in copy.GetComponentsInChildren<Collider2D>(true)) UnityEngine.Object.DestroyImmediate(solid);
        return copy.GetComponentsInChildren<Collider2D>(true).Length == 0;
    }

    /// <summary>Not inlined: lava_picture+solid switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TakesSolids() => true;

    private static PlayMakerFSM? Find() {
        var plat = GameObject.Find(LavaPicture.Path);
        return plat == null ? null : plat.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == LavaPicture.Fsm);
    }
}
