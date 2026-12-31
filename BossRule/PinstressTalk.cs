using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using static BossRule.PinstressRule;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 3773) The game side of <see cref="PinstressRule"/>: the Pinstress asleep in the snow (Peak_07). The game
/// that runs the room tells how she is and lets one player talk to her at a time; in the others the script on SSMP's copy of
/// her follows that, its player reads the game's own lines there, and a yes is carried out in her game. A game that takes the
/// room over goes on from what it was told.
/// </summary>
internal static class PinstressTalk {
    private const string Room = "Peak_07", Body = "Pinstress Boss", Child = "NPC", Script = "NPC Control";
    private const float LookEvery = 0.5f;

    /// <summary>Sends a room word to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private static string? _scene;
    private static bool _host;
    private static float _next;
    private static int _looks;
    private static PlayMakerFSM? _fsm;
    private static PlayMakerNPC? _npc;
    private static GameObject? _sleep;  // the copy's body in the snow, which its script takes out from under it

    private static TalkTurn _turn = new();  // her game's
    private static string _told = "";
    private static Word? _word;  // how she is, in the other games
    private static bool _fresh = true;  // her script here has not been put where she is yet
    private static bool _talking, _broken;

    private static string Me => CopyTalk.Username?.Invoke() ?? "";

    /// <summary>This room loads again under its own name (RoomAgain).</summary>
    public static void LeftRoom() => _scene = null;

    /// <summary>Every frame while connected.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        var host = CopyTalk.SceneHost?.Invoke() == true;
        if (scene != _scene || host != _host) {
            if (_talking) Close();
            if (scene == _scene && _sleep) _sleep!.SetActive(false);  // the copy goes, the body in the snow stayed
            if (scene != _scene) _word = null;
            _scene = scene;
            _host = host;
            _fsm = null;
            _npc = null;
            _sleep = null;
            _turn = new TalkTurn();
            _told = "";
            _fresh = true;
            _talking = _broken = false;
            _looks = 0;
            _next = 0f;
        }

        if (scene != Room || !Shares() || !Find()) return;
        // her script's own start comes first
        if (Mode(_fsm!.ActiveStateName, false) == Snow && _fsm.ActiveStateName is not ("Snow Sleep" or "Hit" or "Heavy Check")) return;
        Ready();
        if (_host) RunHost();
        else RunCopy();
    }

    /// <summary>Another player left the room or the game: its talk is over.</summary>
    public static void Left(string who) {
        if (_host && _turn.Who == who && who != "" && _fsm != null) GiveBack(who);
    }

    /// <summary>A room word of another game's.</summary>
    public static void Echo(string text) {
        if (GameManager.SilentInstance?.sceneName != Room || _scene != Room || !Shares()) return;
        var (kind, who, word) = Parse(text);
        if (!_host) {
            if (word != null) _word = word;
            else if (kind == No && who == Me && _talking) Close();
            return;
        }

        if (kind == Ask) _told = "";
        if (_fsm == null || _npc == null) return;
        switch (kind) {
            case Start when _turn.Take(who, !_fresh && Waits(Now()) && !_npc.IsRunningDialogue):
                Debug.Log($"[BossRule] {Body}: {who} talks to the copy");
                Hold();
                break;
            case Start:
                Send?.Invoke(Room, $"{Prefix}{No}|{who}");
                break;
            case End when _turn.Who == who:
                GiveBack(who);
                break;
            case Yes when _turn.Who == who && who != "":
                Debug.Log($"[BossRule] {Body}: {who} starts her fight");
                _turn.Give(who);
                _fsm.SetState("Accept");
                break;
        }
    }

    private static void RunHost() {
        if (_fresh) {
            _fresh = false;
            // taken over from another game: a talk or a yes under way there is over
            if (_word is { } was) Put(was.Mode == Talk ? was with { Mode = was.Sits ? Awake : Stand } : was, null);
        }

        var mode = Now();
        if (_turn.Who == "" && mode == Talk) _turn.Take(Me, true);
        else if (_turn.Who == Me && mode != Talk) _turn.Give(Me);
        if (_fsm!.ActiveStateName == Held) GivesWay();
        var word = new Word(mode, Var<FsmInt>("Sleep HP").Value, Sits.Value, Var<FsmBool>("Is Defeated").Value, _turn.Who).ToString();
        if (word == _told) return;
        _told = word;
        Send?.Invoke(Room, Prefix + word);
    }

    private static void RunCopy() {
        var mode = Now();
        if (_talking) {
            if (mode == Talk) return;
            _talking = false;
            _word = null;  // told before this end
            Send?.Invoke(Room, $"{Prefix}{(mode == Fight ? Yes : End)}|{Me}");
            return;
        }

        if (_word is not { } word) {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + LookEvery;
            Send?.Invoke(Room, Prefix + Ask);
            return;
        }

        if (_fsm!.ActiveStateName == Held) GivesWay();
        else if (mode == Talk) {
            _talking = true;
            Send?.Invoke(Room, $"{Prefix}{Start}|{Me}");
            return;
        }

        Put(word, _fresh ? null : mode);
        _fresh = false;
    }

    /// <summary>Her script here to how she is in her game (or was); from null: at once, with her figures as they are then.</summary>
    private static void Put(Word word, string? from) {
        Var<FsmInt>("Sleep HP").Value = word.Hp;
        Var<FsmBool>("Is Defeated").Value = word.Beaten;
        if (Goes(from, word) is not { } state) return;
        if (word.Mode == Fight || from == null && word.Mode is not (Snow or Gone)) {
            Sits.Value = word.Mode != Fight && (word.Sits || word.Mode is Asleep or Awake or Sing or After);
            Figure("Sleep Sprite")?.SetActive(false);
            Figure("Sit Sprite")?.SetActive(Sits.Value);
            if (Figure("Parent")?.GetComponent<MeshRenderer>() is { } standing) standing.enabled = !Sits.Value;
        }

        Debug.Log($"[BossRule] {Body}: she goes on here at {state} ({word})");
        if (word.Mode == Talk) Hold();
        else if (word.Mode == Fight) {
            _npc!.Deactivate(false);
            if (_host) StandIn();
            else _fsm!.SetState(state);
        } else _fsm!.SetState(state);
    }

    /// <summary>A game that took the room in the middle of her fight: her script waits for its end, and starts none.</summary>
    private static void StandIn() {
        var starts = _fsm!.Fsm.GetState("Battle Start").Actions.OfType<SendEventByName>().ToArray();
        foreach (var start in starts) start.Enabled = false;
        _fsm.SetState("Battle Start");
        foreach (var start in starts) start.Enabled = true;
    }

    /// <summary>Another player has her talk: she waits, turned to it if she sits.</summary>
    private static void Hold() {
        _broken = false;
        _npc!.Deactivate(false);
        _fsm!.SetState(Held);
        if (Sits.Value && Figure("Sit Sprite")?.GetComponent<tk2dSpriteAnimator>() is { } sitting) sitting.Play("Talk");
    }

    /// <summary>This player had pressed already and was on the walk up to her as another's talk began: the talk that walk
    /// brings ends at once.</summary>
    private static void GivesWay() {
        if (_broken || !_npc!.IsRunningDialogue) return;
        _broken = true;
        _npc.ForceEndDialogue();
        Debug.Log($"[BossRule] {Body}: this player's talk gives way");
    }

    private static void GiveBack(string who) {
        _turn.Give(who);
        if (_fsm!.ActiveStateName == Held) _fsm.SetState("Slump Down");  // as at a talk's own end
    }

    /// <summary>This player's talk broken off: refused, or the room's scene host changed under it.</summary>
    private static void Close() {
        _talking = false;
        if (_npc == null || _fsm == null) return;
        OpenScreens.AnswerNo();
        _npc.ForceEndDialogue();
        Hold();
        Debug.Log($"[BossRule] {Body}: the copy's talk was broken off");
    }

    /// <summary>Once per script: the states added, and in a following game the ways out it may not take.</summary>
    private static void Ready() {
        var fsm = _fsm!.Fsm;
        if (fsm.GetState(Held) != null) return;
        fsm.States = [..fsm.States, ..new[] { Held, Fighting }.Select(name => new FsmState(fsm) { Name = name, Actions = [], Transitions = [] })];
        if (_host) return;
        _sleep = Figure("Sleep Sprite");
        foreach (var state in fsm.States) state.Transitions = state.Transitions.Where(t => !IsCut(state.Name, t.EventName)).ToArray();
        foreach (var heavy in fsm.GetState("Heavy Check").Transitions) (heavy.ToState, heavy.ToFsmState) = ("Snow Sleep", fsm.GetState("Snow Sleep"));
        foreach (var action in fsm.GetState("Hit").Actions.OfType<IntAdd>()) action.Enabled = false;  // her game counts
        foreach (var action in fsm.GetState("Battle Start").Actions.OfType<SendEventByName>()) action.Enabled = false;
        // her fight's roar gives the control back in her game alone
        foreach (var action in fsm.GetState("Accept").Actions.OfType<EndDialogue>()) action.ReturnControl = true;
    }

    private static bool Find() {
        if (_fsm != null && _npc != null) return true;
        if (Time.unscaledTime < _next || _looks >= 20) return false;
        _next = Time.unscaledTime + LookEvery;
        _looks++;
        var name = _host ? Body : Body + "(Clone)";
        _fsm = RoomScan.All<PlayMakerFSM>(true).FirstOrDefault(f =>
            f.FsmName == Script && f.name == Child && f.transform.parent && f.transform.parent.name == name);
        _npc = _fsm == null ? null : _fsm.GetComponent<PlayMakerNPC>();
        return _npc != null;
    }

    private static string Now() => Mode(_fsm!.ActiveStateName, Sits.Value);

    private static FsmBool Sits => Var<FsmBool>("Is Sitting");

    private static T Var<T>(string name) where T : NamedVariable => (T) _fsm!.FsmVariables.GetVariable(name);

    private static GameObject? Figure(string name) => _fsm!.FsmVariables.GetFsmGameObject(name).Value is { } found && found ? found : null;

    /// <summary>Whether the room has one of her. Not inlined: pinstress_wake's twin skips it (it then reads false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
