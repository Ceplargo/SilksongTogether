using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3681) The Sea of Sorrow's submarines are there for every player. The pirates' one rises out of the sea once,
/// as a game's own hero touches its trigger (PirateSubControl): a player stood on a ship that was not there for a friend
/// farther off, or for one who came in later. Now the game in which it rises tells the others, and tells it again when one
/// comes in and asks for the broken props. The submersible is in a room only if it was unlocked as the room loaded: unlocked
/// while a player is in one of its rooms, it is there too. In Bay_Armada each game sent it away as its own hero walked on
/// (NOTES 3898), from under a friend who still stood on it: now it leaves every game once the last player has walked on, and
/// is back while one is beside it again. Every game reads that from where the players are, so nothing is sent.
/// </summary>
internal static class SubsRise {
    public const string Prefix = "Sub up: ";
    private const float NearX = 70f, NearY = 40f;  // the ship is 73 wide: from farther off nobody sees it rise
    private const float LookEvery = 0.5f;
    private const string Submersible = "submersible_outer";

    /// <summary>Sends to the room's other players; whether one is there. Set by the client add-on.</summary>
    public static Action<string, string>? Send;
    public static Func<bool>? Company;

    private static readonly AccessTools.FieldRef<PirateSubControl, bool> Up = AccessTools.FieldRefAccess<PirateSubControl, bool>("hasArrived");
    private static readonly AccessTools.FieldRef<PirateSubControl, Animator> Anim = AccessTools.FieldRefAccess<PirateSubControl, Animator>("animator");
    private static readonly AccessTools.FieldRef<PirateSubControl, int> Arrive = AccessTools.FieldRefAccess<PirateSubControl, int>("arriveAnimId");

    private const string Armada = "Bay_Armada", Control = "Armada Scene State Control";
    private const float LeaveEvery = 0.1f, Settle = 0.25f;  // a copy's first place in a room can be a stale one

    private static float _next;
    private static bool _unlocked;
    private static PlayMakerFSM? _control;  // the script that sends it away, once another player has been in the room with it
    private static string? _scene;
    private static float _since, _nextLeave;
    private static HashSet<GameObject> _on = [];  // the players who have walked on
    private static readonly List<GameObject> Players = [];

    /// <summary>The switch subs_rise's twin turns off (a skipped bool method returns false): each game's submarines are its own.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>Harmony prefix and postfix of PirateSubControl.OnTriggerEventEntered: it rose for this game's hero.</summary>
    public static void RisePrefix(PirateSubControl __instance, out bool __state) => __state = !Up(__instance);

    public static void RisePostfix(PirateSubControl __instance, bool __state) {
        if (__state && Up(__instance) && Shares()) Tell(__instance);
    }

    /// <summary>A player who came into this room asks for what happened in it (BrokenProps' ask). One that has left again
    /// (Bay_01's, as their captain is beaten) stays gone.</summary>
    public static void Asked() {
        if (!Shares()) return;
        foreach (var sub in UnityEngine.Object.FindObjectsByType<PirateSubControl>(FindObjectsSortMode.None)
                     .Where(s => Up(s) && !(Anim(s) is { } anim && anim && anim.GetCurrentAnimatorStateInfo(0).IsName("Leave")))) Tell(sub);
    }

    private static void Tell(PirateSubControl sub) {
        if (Company?.Invoke() == true) Send?.Invoke(sub.gameObject.scene.name, Prefix + PathOf(sub.transform));
    }

    /// <summary>That submarine rose in another player's game: it does here too, or is up already when this hero is far off
    /// (its rise shakes the camera).</summary>
    public static void Heard(string room, string path) {
        if (!Shares() || room != GameManager.SilentInstance?.sceneName) return;
        foreach (var sub in UnityEngine.Object.FindObjectsByType<PirateSubControl>(FindObjectsSortMode.None)
                     .Where(s => PathOf(s.transform) == path && !Up(s))) {
            Up(sub) = true;
            var anim = Anim(sub);
            if (!anim) continue;
            var off = HeroController.SilentInstance is { } hero ? hero.transform.position - sub.transform.position : Vector3.zero;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.enabled = true;
            anim.Play(Arrive(sub), 0, Mathf.Abs(off.x) > NearX || Mathf.Abs(off.y) > NearY ? 1f : 0f);
            Debug.Log($"[BossRule] Submarine {path} is up here too");
        }
    }

    /// <summary>Once per frame while connected: the submersible unlocked while this player is in one of its rooms.</summary>
    public static void Tick() {
        if (Time.unscaledTime < _next || PlayerData.instance is not { } data) return;
        _next = Time.unscaledTime + LookEvery;
        var was = _unlocked;
        _unlocked = data.UnlockedBaySubmersible;
        if (was || !_unlocked || !Shares()) return;
        foreach (var fsm in UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(f => f.FsmName == "Control" && f.name == Submersible && !f.gameObject.activeSelf)) {
            fsm.gameObject.SetActive(true);  // its FSM starts again, and asks again whether it is here
            if (_control is { ActiveStateName: "Leave" }) _control.SetState("Init");  // walked on before it was here
            Debug.Log("[BossRule] The submersible is unlocked: it is here now");
        }
    }

    /// <summary>Harmony prefix of TriggerEnterEventSubscribe.SendEnteredEvent: this hero walks on from the submersible. With
    /// company LeaveTick says when it leaves.</summary>
    public static bool WalksOnPrefix(TriggerEnterEventSubscribe __instance) =>
        !_control || __instance.Fsm?.FsmComponent != _control || !Shares();

    /// <summary>Ten times a second, out of a session too (the last one behind may have quit): the submersible leaves Bay_Armada once
    /// every player has walked on, and is there while one is beside it.</summary>
    public static void LeaveTick() {
        if (Time.unscaledTime < _nextLeave || GameManager.SilentInstance is not { } game || HeroController.SilentInstance is not { } hero) return;
        _nextLeave = Time.unscaledTime + LeaveEvery;
        if (game.sceneName != _scene) {
            (_scene, _control) = (game.sceneName, null);
            _on.Clear();
        }
        if (_scene != Armada || !Shares() || game.IsInSceneTransition || hero.cState.hazardDeath || hero.cState.hazardRespawning) return;
        Players.Clear();
        HiddenAreas.Friends?.Invoke(Players);
        if (!_control) {
            if (Players.Count == 0) return;  // alone: the game's own way
            _control = GameObject.Find(Control) is { } found && found ? found.GetComponent<PlayMakerFSM>() : null;
            if (!_control) return;
        }
        Players.Add(hero.gameObject);
        if (_control!.FsmVariables.GetFsmObject("Leave Trigger").Value is not TriggerEnterEvent trigger || !trigger ||
            _control.FsmVariables.GetFsmGameObject("Submersible").Value is not { activeInHierarchy: true } sub) return;
        var box = trigger.GetComponent<Collider2D>().bounds;
        _on = [.. Players.Where(p => p && SubLeaveRule.On(p.transform.position.x, p.transform.position.y,
            box.min.x, box.max.x, box.min.y, sub.transform.position.y, _on.Contains(p)))];
        var leaves = _on.Count == Players.Count;
        // any other state: it brings this hero in
        if (_control.ActiveStateName is not ("Init" or "End" or "Here" or "Leave") || leaves == (_control.ActiveStateName == "Leave")) {
            _since = Time.unscaledTime;
            return;
        }
        if (Time.unscaledTime - _since < Settle) return;
        _control.SetState(leaves ? "Leave" : "Here");
        Debug.Log($"[BossRule] The submersible {(leaves ? "leaves: every player has walked on" : "is back: a player is beside it")}");
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
