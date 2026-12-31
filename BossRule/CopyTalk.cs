using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using static BossRule.CopyTalkRule;

namespace BossRule;

/// <summary>
/// (0.7.1 World, S27 and S29; NOTES 2808) The game side of <see cref="CopyTalkRule"/>. In a game that is not the scene
/// host, SSMP's copy of him has its talk FSM switched on while the real one waits for a talk: its player reads the game's
/// own lines there, with the copy's body left to SSMP. Its result goes to the scene host's game: Garmond's spar starts,
/// the knight leaves. Meanwhile that game's own talk is off. While the spar is on, every player in the room has the place
/// to wake his Setup 1 gives his runner's alone. (0.7.4) The Second Sentinel's fight begins once a copy's talk with her is
/// through; her wake is the start the gate holds until everyone is in (StartGate).
/// </summary>
internal static class CopyTalk {
    private const float AskEvery = 0.5f;
    private const string Marker = "Death Respawn Marker Garmond";

    /// <summary>Sends a room word to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Whether this game is its room's scene host, and this player's name; set by the client add-on.</summary>
    public static Func<bool>? SceneHost;

    public static Func<string>? Username;

    private static string? _scene;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _scene = null;

    private static bool _host;
    private static float _next;
    private static int _looks;
    private static PlayMakerFSM? _body, _fsm;  // his Control and his talk's FSM, the real one's or the copy's
    private static PlayMakerNPC? _npc;

    private static TalkTurn _turn = new();  // the scene host's
    private static string _told = "";
    private static bool _held;  // its own talk put off for another player's
    private static bool _broken;  // its player's press, under way as that talk began, broken off
    private static bool _through;  // the Second Sentinel's talk is, in the game of the player who had it
    private static FsmFloat? _leaveAt;  // how far the knight lets his player go
    private static float _leaveWas;
    private static float _stood;  // how long he has stood over the player he beat

    private static (string Waits, bool Spar, string Who)? _word;  // the scene host's state, in the other games
    private static string? _offered;
    private static bool _talking, _readied, _woke;
    private static bool _beaten;  // this player woke from a spar lost to him, and he has not spoken of it yet

    private static string Me => Username?.Invoke() ?? "";

    /// <summary>Every frame while connected.</summary>
    public static void Tick() {
        var scene = GameManager.SilentInstance?.sceneName;
        var host = SceneHost?.Invoke() == true;
        if (scene != _scene || host != _host) {
            if (_talking) Close();
            if (scene != _scene) _beaten = false;
            _scene = scene;
            _host = host;
            Forget();
        }

        if (In(scene) is not { } talker || !Talks() || !Find(talker, host)) return;
        if (host) RunHost(talker);
        else RunCopy(talker);
    }

    /// <summary>Harmony postfix on RespawnMarker.RespawnedHere: this player woke where a spar lost to Garmond leaves it. The
    /// game has a line of his for that (his talk's Hero Respawned); the copy's talk had his usual offer, since the player
    /// left in the room runs him by then (probe_garmond_line, 2026-12-19).</summary>
    public static void WokePostfix(RespawnMarker __instance) {
        if (__instance.name == Marker) _beaten = true;
    }

    /// <summary>Another player left the room or the game: its talk is over.</summary>
    public static void Left(string who) {
        if (!_host || _turn.Who != who || In(_scene) == null) return;
        _turn.Give(who);
        FreeKnight();
    }

    /// <summary>A room word of another game's.</summary>
    public static void Echo(string word) {
        if (In(_scene) is not { } talker || GameManager.SilentInstance?.sceneName != _scene || !Talks()) return;
        var (kind, waits, spar, who) = Parse(word);
        if (!_host) {
            if (kind == State) _word = (waits, spar, who);
            else if (kind == No && who == Me && _talking) Close();
            return;
        }

        if (_body == null || _npc == null || _fsm == null) return;
        switch (kind) {
            case Ask:
                _told = "";
                break;
            case Start when _turn.Take(who, Waits(talker, _body.ActiveStateName) != "" && !_npc.IsRunningDialogue):
                Debug.Log($"[BossRule] {talker.Body}: {who} talks to the copy");
                if (talker == Knight) {
                    HoldKnight();
                    if (_body.ActiveStateName == "Idle") _body.SetState("Wake");
                }

                break;
            case Start:
                Send?.Invoke(_scene!, $"{Prefix}{No}|{who}");
                break;
            case Up when talker == Sentinel && _turn.Who == who:
                WakeHer();
                break;
            case End when _turn.Give(who):
                FreeKnight();
                _through = talker == Sentinel;
                if (_through) WakeHer();  // back asleep as this game's own talk gave way to one begun at her bow
                if (talker == Knight && _body.ActiveStateName is "Idle" or "Wake" or "Bow To Idle" or "Bowing Idle" or "Sing" or "Sing End") {
                    _body.SetState("Leave Antic");
                }

                break;
            case Yes when _turn.Give(who) && _body.ActiveStateName == "Cit NPC":
                Debug.Log($"[BossRule] {talker.Body}: {who} starts his spar");
                if (_npc.IsRunningDialogue) _npc.ForceEndDialogue();
                _npc.gameObject.SetActive(false);  // as his talk's own Battle Start
                _body.SendEvent("BATTLE START");
                break;
        }
    }

    private static void RunHost(Talker talker) {
        _beaten = false;  // his own talk here knows
        FreeWinner(talker);
        if (_through && _body!.ActiveStateName == "Bowing") {
            _through = false;
            _body.SetState(talker.Done);
        }

        var waits = _through ? "" : Waits(talker, _body!.ActiveStateName);
        if (_turn.Who == "" && _npc!.IsRunningDialogue) _turn.Take(Me, true);
        else if (_turn.Who == Me && !_npc!.IsRunningDialogue) _turn.Give(Me);
        if (_turn.Who != "" && _turn.Who != Me) {
            if (!_npc!.IsDisabled) _npc.Deactivate(false);
            _held = true;
            // its player had pressed already and was on the walk up to him: the talk that walk brings ends at once
            if (_npc.IsRunningDialogue && !_broken) {
                _broken = true;
                _npc.ForceEndDialogue();
                _fsm!.SetState(talker == Garmond ? "Idle" : talker == Sentinel ? "Sleeping" : "Bowing Idle");
                Debug.Log($"[BossRule] {talker.Body}: this player's talk gives way to {_turn.Who}'s");
            }
        } else if (_held) {
            _held = _broken = false;
            if (waits != "") _npc!.Activate();
        }

        var spar = Sparring(talker, _body!.ActiveStateName, _body.FsmVariables.FindFsmBool("Hero Battle")?.Value == true);
        Wake(spar);
        var word = Word(waits, _turn.Who, spar);
        if (word == _told) return;
        _told = word;
        Send?.Invoke(_scene!, Prefix + word);
    }

    /// <summary>He beat the player whose game ran him, and this one took the room: he stood over nobody for good, with no
    /// talk for either player (probe_garmond_line, 2026-12-19). He gives the spar up, as with nobody near.</summary>
    private static void FreeWinner(Talker talker) {
        _stood = _body!.ActiveStateName == Won ? _stood + Time.deltaTime : 0f;
        var up = HeroController.SilentInstance is { } hero && !hero.cState.dead && PlayerData.instance.health > 0;
        if (!Stuck(talker, _body.ActiveStateName, up, _stood)) return;
        if (_body.FsmVariables.FindFsmBool(Won) is { } won) won.Value = false;  // else his next spar ends at its first Idle
        Debug.Log($"[BossRule] {talker.Body}: he beat a player no longer here, and gives the spar up");
        _body.SetState(GivesUp);
    }

    private static void RunCopy(Talker talker) {
        if (_word is not { } word) {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + AskEvery;
            Send?.Invoke(_scene!, Prefix + Ask);
            return;
        }

        Wake(word.Spar);
        if (_talking) {
            if (talker == Sentinel && !_woke && _fsm!.ActiveStateName == "Wake") {
                _woke = true;
                Send?.Invoke(_scene!, $"{Prefix}{Up}|{Me}");
            }

            if (_fsm!.ActiveStateName == talker.Done) Finish(talker == Garmond ? Yes : End);
            else if (!_npc!.IsRunningDialogue && _fsm.ActiveStateName == "Idle") Finish(End);
            return;
        }

        var offer = Offers(word.Waits, word.Who, Me) && _body!.gameObject.activeInHierarchy ? word.Waits : null;
        // pressed as another player's talk began, and still on the walk up to him: the talk that walk brings ends at once
        if (offer == null && InteractManager.BlockingInteractable == _npc) {
            if (_npc!.IsRunningDialogue && _offered != null) Close();
            return;
        }

        if (offer != _offered) {
            _offered = offer;
            if (offer != null) Offer(talker, offer);
            else Withdraw(talker);
        }

        // he can wait for a talk before this player is up again
        if (_offered != null && _beaten && Remembers() && _fsm!.FsmVariables.FindFsmBool("Hero Respawned") is { } lost) {
            lost.Value = true;  // put back to false as he says it
            _beaten = false;
        }

        if (_offered == null || !_npc!.IsRunningDialogue) return;
        _talking = true;
        _woke = false;
        Send?.Invoke(_scene!, $"{Prefix}{Start}|{Me}");
    }

    /// <summary>The copy's talk on: its FSM in the state it waits in, so its own start (the knight's sighting, counted
    /// once) never runs here.</summary>
    private static void Offer(Talker talker, string waits) {
        Ready(talker);
        if (talker.Child != "") _npc!.gameObject.SetActive(true);
        _fsm!.Fsm.StartState = waits;
        _fsm.enabled = true;
        if (!_fsm.Fsm.Started) _fsm.Fsm.Start();
        _fsm.SetState(waits);
        _npc!.Activate();
        Debug.Log($"[BossRule] {talker.Body}: the copy takes a talk ({waits})");
    }

    private static void Withdraw(Talker talker) {
        _npc!.Deactivate(false);
        _fsm!.enabled = false;
        if (talker.Child != "") _npc.gameObject.SetActive(false);
    }

    private static void Finish(string how) {
        _talking = false;
        _offered = null;
        _npc!.Deactivate(false);
        _fsm!.enabled = false;
        // the state his talk was told in may have come before this end
        _word = null;
        Send?.Invoke(_scene!, $"{Prefix}{how}|{Me}");
    }

    /// <summary>This player's talk broken off: refused, or the room's scene host changed under it.</summary>
    private static void Close() {
        _talking = false;
        _offered = null;
        if (_npc == null) return;
        OpenScreens.AnswerNo();
        _npc.ForceEndDialogue();
        _npc.Deactivate(false);
        if (_fsm != null) _fsm.enabled = false;
        Debug.Log("[BossRule] the copy's talk was broken off");
    }

    /// <summary>Once per copy: its talk FSM keeps the lines and leaves the body, SSMP's, alone.</summary>
    private static void Ready(Talker talker) {
        if (_readied) return;
        _readied = true;
        foreach (var name in talker == Garmond ? new[] { "Idle" } : ["Idle", "Bowing Idle", "Dlg Wake", "Dlg Bow To Idle", "Convo Check"]) {
            if (_fsm!.Fsm.GetState(name) is not { } state) continue;
            foreach (var action in state.Actions) {
                if (action is CheckHeroPerformanceRegion or Tk2dPlayAnimation or FaceObjectV4 or PlayAudioEvent or GetXDistance or FloatCompare) {
                    action.Enabled = false;
                }
            }
        }

        foreach (var action in talker == Sentinel ? HerTalk.SelectMany(s => _fsm!.Fsm.GetState(s)?.Actions ?? []) : []) {
            if (action is not (RunDialogue or EndDialogue or ActivateInteractible or Wait)) action.Enabled = false;
        }

        if (_fsm!.Fsm.GetState(talker.Done) is not { } done) return;
        done.Transitions = [];
        foreach (var action in done.Actions) {
            if (action is EndDialogue end) end.ReturnControl = true;  // his Player Regain Control runs in his runner's game
            else action.Enabled = false;
        }
    }

    private static bool Find(Talker talker, bool host) {
        if (_body != null && _fsm != null && _npc != null) return true;
        // a room he is not in has no copy: the looks stop
        if (Time.unscaledTime < _next || _looks >= 20) return false;
        _next = Time.unscaledTime + AskEvery;
        _looks++;
        var name = host ? talker.Body : talker.Body + "(Clone)";
        _body = RoomScan.All<PlayMakerFSM>(true).FirstOrDefault(f => f.name == name && f.FsmName == "Control");
        var at = _body == null ? null : talker.Child == "" ? _body.transform : _body.transform.Find(talker.Child);
        if (at == null) return false;
        _fsm = talker.Fsm == "Control" ? _body : at.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == talker.Fsm);
        _npc = at.GetComponent<PlayMakerNPC>();
        _readied = false;
        return _fsm != null && _npc != null;
    }

    /// <summary>While his spar is on: where a player it beats wakes, given again once a death has used it.</summary>
    private static void Wake(bool spar) {
        if (!spar || HeroController.SilentInstance is not { } hero || hero.cState.dead || GameManager.SilentInstance is not { } gm ||
            !string.IsNullOrEmpty(PlayerData.instance.nonLethalRespawnMarker)) return;
        gm.SetNonlethalDeathRespawn(Marker, 0, false);
    }

    /// <summary>Whether the copy's talk knows of a lost spar. Not inlined: a check's red skips it (it then reads false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Remembers() => true;

    /// <summary>As by a sound: she then bows and waits.</summary>
    private static void WakeHer() {
        if (_body!.ActiveStateName == "Sleeping") _body.SendEvent("WAKE");
    }

    private static void HoldKnight() {
        if (_leaveAt != null || _body!.Fsm.GetState("Bowing Idle")?.Actions.OfType<FloatCompare>().FirstOrDefault() is not { } far) return;
        _leaveAt = far.float2;
        _leaveWas = _leaveAt.Value;
        _leaveAt.Value = float.MaxValue;
    }

    private static void FreeKnight() {
        if (_leaveAt != null) _leaveAt.Value = _leaveWas;
        _leaveAt = null;
    }

    private static void Forget() {
        FreeKnight();
        _body = _fsm = null;
        _npc = null;
        _turn = new TalkTurn();
        _told = "";
        _word = null;
        _offered = null;
        _talking = _readied = _held = _broken = _through = false;
        _looks = 0;
        _next = 0f;
    }

    /// <summary>Whether a copy takes a talk. Not inlined: copy_talk's twin skips it (it then reads false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Talks() => true;
}
