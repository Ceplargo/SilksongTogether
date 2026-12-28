using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3) The game side of <see cref="RisingSea"/>. Each game's sea keeps its own Control (its sounds, its shakes, its
/// own hero's catch); with another player in the room its height is the room's: the scene host's game moves it and tells
/// it four times a second, every game puts its own sea there each frame. A game whose hero comes in under the sea, or
/// was left under it, takes the game's own hazard respawn up to the ledge the rise starts from, as a catch, at no mask.
/// The galleon's water has no such ledge: a player who comes in under it has it back at its bottom, for everyone.
/// </summary>
internal static class SeaFollow {
    private const string Storm = "Storm/Ocean Rise Control";
    private const string Escape = "Scene Control/Escape";
    private const float TellEvery = 0.25f;
    // a caught player's own sea stays at its bottom until the scene host's word of it can be back
    private const float OwnResetS = 1.5f;

    /// <summary>Sends a room word to the room's other players, unlogged; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>SSMP's client manager; set by the client add-on.</summary>
    public static IClientManager? Client;

    private static string? _scene;
    private static RisingSea.Sea? _room;
    private static Transform? _control;
    private static GameObject? _sea;
    private static PlayMakerFSM? _fsm, _start;
    private static HazardRespawnMarker? _ledge;
    private static string _state = "";
    private static bool _on, _rising, _told, _cameIn;
    private static float _y, _speed, _stoppedAt, _tellAt, _ownResetAt, _upAt;
    private static readonly NewestStamps Stamps = new();

    /// <summary>This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    /// <summary>The scene host changed: the stamps so far were another game's clock.</summary>
    public static void HostChanged() => Stamps.Clear();

    /// <summary>Whether the room has one sea. Not inlined: rising_sea's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    private static bool Host => Client?.IsSceneHost == true;

    private static List<Vector3> Others() => Client == null ? [] : Client.Players
        .Where(p => p.IsInLocalScene && p.PlayerObject != null).Select(p => p.PlayerObject!.transform.position).ToList();

    /// <summary>Every frame, after the games' own Updates have moved each sea.</summary>
    public static void LateTick() {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            _scene = scene;
            _room = RisingSea.Of(scene);
            _control = null;
            _sea = null;
            _on = _told = _cameIn = false;
            _state = "";
            Stamps.Clear();
        }

        if (_room == null || !Follows() || !Look() || HeroController.SilentInstance is not { } hero) return;
        if (!_sea!.activeInHierarchy) {
            _on = false;  // not started yet, or the storm is over
            _state = "";
            return;
        }

        var others = Others();
        if (!_on) {
            Begin(RisingSea.Started);
            _y = _sea.transform.position.y;
        }

        Watch();
        if (others.Count == 0) {  // alone in the room: the game's own sea
            _y = _sea.transform.position.y;
            return;
        }

        if (Host) {
            if (!_rising && RisingSea.GoesOn(Time.time - _stoppedAt)) {
                Debug.Log("[BossRule] Rising sea: nobody came back from the catch, it goes on");
                Take(RisingSea.Reset);
                Take(RisingSea.Rise);
            }

            others.Add(hero.transform.position);
            _speed = RisingSea.Speed(_room, _y, others.Select(p => (p.x, p.y)));
        }

        if (_rising) _y = RisingSea.Step(_room, _y, _speed, Time.deltaTime);
        var at = _sea.transform.position;
        _sea.transform.position = new Vector3(at.x, _y, at.z);
        if (Host && Time.unscaledTime >= _tellAt) Tell();
        if (_room == RisingSea.Storm) Lift(hero);
        else if (!_cameIn && _told && hero.acceptingInput) ComeIn(hero);
    }

    /// <summary>The galleon's water stood over the door this player came in by: back to its bottom, as after a catch.</summary>
    private static void ComeIn(HeroController hero) {
        _cameIn = true;
        if (Host || _y < _room!.BottomY + 2f || !RisingSea.Under(hero.transform.position.y, _y)) return;
        Debug.Log($"[BossRule] Rising sea: this player came in under it ({hero.transform.position.y:0.0} of {_y:0.0}): back to its bottom");
        _ownResetAt = Time.unscaledTime;
        foreach (var word in new[] { RisingSea.Stop, RisingSea.Reset, RisingSea.Rise }) {
            Take(word);
            Say(word);
        }
    }

    /// <summary>The sea is on in this game: it rises from its own place (told, unless a told one began it).</summary>
    private static void Begin(string word) {
        _on = _rising = true;
        _speed = 1f;
        _ownResetAt = float.NegativeInfinity;
        if (word.Length > 0) Say(word);
        Debug.Log($"[BossRule] Rising sea: on ({(word.Length > 0 ? "this game's own" : "another player's")})");
    }

    /// <summary>This game's own sea went on to another state: a catch's steps, taken here and told.</summary>
    private static void Watch() {
        var state = _fsm!.ActiveStateName ?? "";
        if (state == _state) return;
        var word = RisingSea.Told(_state, state);
        _state = state;
        if (word.Length == 0) return;
        if (word == RisingSea.Reset) _ownResetAt = Time.unscaledTime;
        Take(word);
        Say(word);
        Debug.Log($"[BossRule] Rising sea: this game's {word} at {_y:0.00}");
    }

    /// <summary>A catch's step, this game's or another's.</summary>
    private static void Take(string word) {
        if (word == RisingSea.Stop) {
            _rising = false;
            _stoppedAt = Time.time;
        } else if (word == RisingSea.Reset) {
            _y = _room!.BottomY;
        } else if (word == RisingSea.Rise && !_rising) {
            _rising = true;
            Again();
        }

        _tellAt = 0f;
    }

    /// <summary>A sea that had come to its top in this game rises again (its sound, its end's shake and splash).</summary>
    private static void Again() {
        if (_fsm!.ActiveStateName is not ("End" or "Rise End")) return;
        _fsm.SetState(_room!.RiseState);
        _state = _room.RiseState;
    }

    private static void Tell() {
        _tellAt = Time.unscaledTime + TellEvery;
        Say(RisingSea.At(_rising, _y, _speed));
    }

    private static void Say(string word) =>
        Send?.Invoke(_scene!, RisingSea.Prefix + OwnClocks.Stamp(Time.unscaledTime, word));

    /// <summary>Another game's word: its start or catch, or the scene host's sea.</summary>
    public static void Echo(string text) {
        if (_room == null || GameManager.SilentInstance?.sceneName != _scene || !Follows() || !Look()) return;
        if (!OwnClocks.TryStamp(text, out var sentAt, out var word)) return;
        if (!_on && !Join()) return;
        if (!RisingSea.TryParse(word, out var rising, out var y, out var speed)) {
            if (word != RisingSea.Started) Debug.Log($"[BossRule] Rising sea: another player's {word} at {_y:0.00}");
            Take(word);
            return;
        }

        if (Host || Stamps.Older("sea", sentAt, out _)) return;
        if (Time.unscaledTime - _ownResetAt < OwnResetS && y > _room.BottomY + 2f) return;
        if (rising && !_rising) Again();
        _rising = rising;
        _y = y;
        _speed = speed;
        _told = true;
    }

    /// <summary>The sea another player set off starts here too, as its start area would start it, without the roar that
    /// holds a hero still: this one may be in the air, or in the water. False while the room is still loading.</summary>
    private static bool Join() {
        if (!_control!.gameObject.activeInHierarchy) return false;
        if (!_sea!.activeSelf) {
            if (_room != RisingSea.Storm || _start!.ActiveStateName != "Idle") return false;
            foreach (var roar in _start.FsmStates.SelectMany(s => s.Actions).OfType<StartRoarEmitterV2>()) roar.Enabled = false;
            _start.SetState("Rumble Start");
            if (!_sea.activeSelf) return false;
        }

        Begin("");
        _y = _sea.transform.position.y;
        return true;
    }

    /// <summary>No way back that lies under the sea, and no hero left under it.</summary>
    private static void Lift(HeroController hero) {
        if (RisingSea.Drowned(PlayerData.instance.hazardRespawnLocation.y)) PlayerData.instance.SetHazardRespawn(_ledge);
        var c = hero.cState;
        if (!RisingSea.Under(hero.transform.position.y, _y) || Time.time - _upAt < 5f || !hero.acceptingInput || c.dead ||
            c.hazardDeath || c.hazardRespawning || c.transitioning) return;
        _upAt = Time.time;
        Debug.Log($"[BossRule] Rising sea: this player is under it ({hero.transform.position.y:0.0} of {_y:0.0}): up to its ledge");
        hero.StartCoroutine(Traverse.Create(hero).Method("DieFromHazard", HazardType.PIT, 0f).GetValue<IEnumerator>());
    }

    private static bool Look() {
        if (_sea != null) return true;
        if (_room == RisingSea.Galleon) return LookInGalleon();
        var control = GameObject.Find("Scene States")?.transform.Find(Storm);
        if (control == null || control.Find("Ocean Parent Hazard") is not { } sea || control.Find("Start Range") is not { } start ||
            control.parent.Find("Hazard Respawn Trigger v2 (4)/Hazard Respawn Marker") is not { } ledge) return false;
        _fsm = sea.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "Control");
        _start = start.GetComponent<PlayMakerFSM>();
        _ledge = ledge.GetComponent<HazardRespawnMarker>();
        if (_fsm == null || _start == null || _ledge == null) return false;
        _control = control;
        _sea = sea.gameObject;
        return true;
    }

    private static bool LookInGalleon() {
        var control = GameObject.Find(Escape)?.transform;
        _fsm = control == null ? null : control.GetComponentsInChildren<PlayMakerFSM>(true).FirstOrDefault(f => f.FsmName == "Rise Control Custom");
        if (_fsm == null) return false;
        _control = control;
        _sea = _fsm.gameObject;
        return true;
    }
}
