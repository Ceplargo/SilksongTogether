using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using static BossRule.NpcPlaceRule;

namespace BossRule;

/// <summary>
/// (0.7.3) The game side of <see cref="NpcPlaceRule"/>. The game that runs the room (the scene host's) tells where they are
/// at each change and every <see cref="TellAgain"/> s, so a late arrival gets it too; the others bring theirs there by the
/// character's own states. The bartender stands still everywhere while a player talks with them. The mansion's attendant
/// comes forward in every game when one player calls or makes a noise, and leaves when no player is left by them. Their
/// talks, gifts and wishes stay each game's own.
/// </summary>
internal static class NpcPlaces {
    public const string Prefix = "NpcPlace:";
    private const string Tavern = "Bay_Island_Tavern_Interior", Mansion = "Bay_Mansion_Interior", Front = "front", Behind = "behind",
        Talk = "talk|", TalkEnd = "talked|";
    private const float TellAgain = 2, Fresh = 3;

    /// <summary>Sends a room state to the room's other players, unlogged; set by the client add-on, as the rest.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? SceneHost;
    public static Func<string?>? Username;
    public static Action<List<GameObject>>? Friends;

    private static readonly System.Random Draws = new();  // not the game's own random numbers
    private static readonly HashSet<string> Talkers = new();
    private static readonly List<GameObject> Others = new();
    private static string? _scene;
    private static PlayMakerFSM? _npc;
    private static Transform? _rummage;
    private static FsmStateAction[] _waits = [];
    private static float _loaded, _nextLook, _nextTell, _moveAt;
    private static (string Where, float X)? _told;  // their place in the room
    private static bool _talks, _following;
    private static string _was = "", _wasBehind = "";

    /// <summary>The switch npc_places' twin turns off: each game's own place, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    /// <summary>Another player came into the room: told at once.</summary>
    public static void Came() => _nextTell = 0;

    public static void Left(string player) => Talkers.Remove(player);

    public static void Echo(string word) {
        if (word.StartsWith(Talk)) Talkers.Add(word.Substring(Talk.Length));
        else if (word.StartsWith(TalkEnd)) Talkers.Remove(word.Substring(TalkEnd.Length));
        else if (word == MansionBoards.Up) MansionBoards.Told();
        else if (Read(word) is { } told) {
            if (told.Where != _told?.Where) _nextTell = 0;  // the leading game's answer
            _told = told;
        }
    }

    public static void Tick(bool connected) {
        var scene = GameManager.SilentInstance?.sceneName;
        if (scene != _scene) {
            (_scene, _npc, _told, _loaded, _nextLook) = (scene, null, null, Time.unscaledTime, 0);
            Talkers.Clear();
            MansionBoards.NewRoom();
        }

        if (scene is not (Tavern or Mansion)) return;
        if (_npc == null && !Find(scene == Tavern ? "Tavern Bartender NPC" : "Bay Mansion Attendant")) return;
        if (connected && scene == Mansion) MansionBoards.Tick(_npc!, Say);
        var follows = connected && Shares();
        if (!follows && _waits.All(w => w.Enabled)) return;
        var lead = SceneHost?.Invoke() != false;
        foreach (var wait in _waits) wait.Enabled = !follows || lead && NpcPlaceRule.Way(wait.State.Name) != 0;
        var state = _npc!.ActiveStateName;
        if (state is "Idle" or "Idle Out Range" && (!follows || _was == "")) _npc.SetState(state);  // its wait dropped, or on again
        if (follows) {
            if (scene == Tavern) Bartender(lead, state);
            else Attendant(lead, state);
        }

        _was = state;
    }

    private static bool Find(string name) {
        if (Time.unscaledTime < _nextLook) return false;
        _nextLook = Time.unscaledTime + (Time.unscaledTime - _loaded < Fresh ? 0.1f : 1);
        _npc = UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)
            .FirstOrDefault(f => f.name == name && f.FsmName == "Dialogue");
        if (_npc == null) return false;
        _rummage = GameObject.Find("Rummage Parent")?.transform;
        _waits = _npc.FsmStates.Where(s => s.Name is "Idle" or "Move L" or "Move R" or "Idle Out Range")
            .SelectMany(s => s.Actions).Where(a => a is WaitRandom).ToArray();
        (_was, _wasBehind, _talks, _following, _moveAt) = ("", "", false, false, 0);
        return true;
    }

    private static void Bartender(bool lead, string state) {
        var x = _npc!.transform.position.x;
        var talks = Talks(state);
        if (talks != _talks && Username?.Invoke() is { } me) {
            _talks = talks;
            Say((talks ? Talk : TalkEnd) + me);
        }

        if (!lead) {
            if (_told is not { } told || state == "Init" || !int.TryParse(told.Where, out var way)) return;
            if (!_following) {
                _following = true;
                if (Time.unscaledTime - _loaded < Fresh) SetX(told.X);
            } else if (Step(state, way, x, told.X) is { } next) {
                _npc.SetState(next);
            }

            return;
        }

        var walks = NpcPlaceRule.Way(state);
        if (state != "Idle" || Talkers.Count > 0) _moveAt = 0;
        else if (_moveAt == 0) _moveAt = Time.time + Between(3, 6);  // the script's own times
        else if (Time.time >= _moveAt) _npc.SendEvent("MOVE");
        if (Talkers.Count > 0 && walks != 0) _npc.SetState(state + " End");
        Lead(walks.ToString(), x);
    }

    private static void Attendant(bool lead, string state) {
        var x = _npc!.transform.position.x;
        var behind = _rummage == null ? null : _rummage.GetComponentsInChildren<PlayMakerFSM>()
            .FirstOrDefault(f => f.FsmName == "Rummage");
        var rummages = behind == null ? "" : behind.ActiveStateName;
        var fresh = !lead && !_following && Time.unscaledTime - _loaded < Fresh;
        if (_told == null && lead) {
            if (state.StartsWith("Idle")) _told = (Front, x);
            else if (state == "Rummage BG" && rummages == "Idle") _told = (behind!.name, x);
        }

        // this game's own player called them or made a noise, or their talk sends them behind: told to the room
        var leaves = rummages != _wasBehind && rummages is "Noise Leave" or "Deactivate" && _told?.Where != Front;
        if (leaves || state == "Enter" && _was != state && (_told?.Where != Front || Mathf.Abs(_told.Value.X - x) > 0.1f)) {
            Tell(Front, rummages == "Deactivate" ? CalledTo(x) : x);
        } else if (state == "Disappear Start" && _was != state && _told?.Where == Front) {
            Tell(Behind, x);
        }

        _wasBehind = rummages;
        if (_told is not { } told) return;
        if (told.Where == Front) {
            if (state == "Rummage BG" && rummages == "Idle") {
                SetX(told.X);
                if (fresh) Appear(behind!.gameObject);
                else behind!.SendEvent("NOISE");
            }
        } else if (state is "Idle In Range" or "Idle Out Range") {
            _npc.SetState(fresh ? "Rummage BG" : "Disappear Start");
        } else if (state == "Rummage BG" && rummages == "Idle" && behind!.name != told.Where) {
            if (lead) Tell(behind.name, x);
            else if (_rummage!.Find(told.Where) is { } place) {
                behind.gameObject.SetActive(false);
                place.gameObject.SetActive(true);
            }
        }

        if (!lead) {
            _following = true;
            return;
        }

        if (state != "Idle Out Range" || FriendNear()) _moveAt = 0;
        else if (_moveAt == 0) _moveAt = Time.time + Between(15, 20);
        else if (Time.time >= _moveAt) _npc.SendEvent("LEAVE");
        Lead(_told.Value.Where, _told.Value.X);
    }

    // where a call brings them, as their script's Reposition? puts them: by the caller, or by the boards once those are up
    private static float CalledTo(float x) {
        var own = _npc!.FsmVariables;
        if (PlayerData.instance.GetBool("BayMansionAttendantPutUpBoards")) return own.GetFsmFloat("Enter Default X").Value;
        return HeroController.SilentInstance is { } hero
            ? Mathf.Clamp(hero.transform.position.x + 3.5f, own.GetFsmFloat("Enter Range Min X").Value, own.GetFsmFloat("Enter Range Max X").Value)
            : x;
    }

    // in front as the room comes up, with none of the way there: what their Enter turns on
    private static void Appear(GameObject behind) {
        behind.SetActive(false);
        var enter = _npc!.FsmStates.First(s => s.Name == "Enter");
        foreach (var action in enter.Actions.Where(a => a.GetType().Name is "SetMeshRenderer" or "ActivateLookAnimNPC" or "EnableBehaviour")) {
            action.Init(enter);
            action.OnEnter();
        }

        _npc.SetState("To Idle");
    }

    private static bool FriendNear() {
        if (_npc!.FsmVariables.GetFsmGameObject("Stay Range")?.Value is not { } range || !range.TryGetComponent<Collider2D>(out var box)) return false;
        Others.Clear();
        Friends?.Invoke(Others);
        return Others.Any(o => box.OverlapPoint(o.transform.position));
    }

    private static void Lead(string where, float x) {
        if (_told?.Where != where || Time.unscaledTime >= _nextTell) Tell(where, x);
    }

    private static void Tell(string where, float x) {
        _told = (where, x);
        _nextTell = Time.unscaledTime + TellAgain;
        Say(NpcPlaceRule.Tell(where, x));
    }

    private static void Say(string word) => Send?.Invoke(_scene!, Prefix + word);

    private static float Between(float least, float most) => least + (float) Draws.NextDouble() * (most - least);

    private static void SetX(float x) {
        var at = _npc!.transform.position;
        _npc.transform.position = new Vector3(x, at.y, at.z);
    }
}
