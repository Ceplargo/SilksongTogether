using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 hits, NOTES 2608) A Cogworker at work (Cog_05, Cog_06, Cog_07, Song_27, Song_29) turns on whichever player
/// taunts beside it. Hornet's FSM sends DID TAUNT in the taunting player's game only, and the room's other games run a
/// copy of the Cogworker whose FSMs are off, so only the room owner's own taunts reached it. A game whose hero taunts
/// tells the room where it stood; the scene host's game then does what each idle detect_taunt does for its own hero: it
/// measures from its owner to that place and, within Range, sends its owner TAUNT RECEIVED (<see cref="TauntHearing"/>).
/// </summary>
internal static class TauntHeard {
    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    public static Func<bool>? SceneHost;

    private static readonly int EventHash = TauntHearing.Event.GetHashCode();

    /// <summary>EventRegister.SendEvent(int, GameObject): this game's hero taunted; the room is told where.</summary>
    public static void SendPostfix(int eventNameHash) {
        if (eventNameHash != EventHash || Send == null || HeroController.SilentInstance is not { } hero || hero == null ||
            GameManager.SilentInstance?.sceneName is not { } scene) return;
        var at = hero.transform.position;
        Send(scene, TauntHearing.Format(at.x, at.y, at.z));
    }

    /// <summary>Another player's taunt here: in the scene host's game, each idle detect_taunt in range hears it.</summary>
    public static void Echo(string scene, string body) {
        if (GameManager.SilentInstance?.sceneName != scene || SceneHost?.Invoke() != true || !PassesTaunts() ||
            TauntHearing.Parse(body) is not { } at) return;
        var place = new Vector3(at.X, at.Y, at.Z);
        var heard = 0;
        foreach (var fsm in UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) {
            if (fsm.FsmName != TauntHearing.Listener || !fsm.enabled || fsm.ActiveStateName != TauntHearing.Idle) continue;
            var range = fsm.FsmVariables.FindFsmFloat("Range");
            var owner = fsm.gameObject;
            if (range == null || !TauntHearing.Hears(range.Value, Vector3.Distance(owner.transform.position, place))) continue;
            foreach (var other in owner.GetComponents<PlayMakerFSM>()) other.SendEvent(TauntHearing.Received);
            heard++;
        }

        Debug.Log($"[BossRule] another player taunted at ({at.X:F1}, {at.Y:F1}): heard by {heard} Cogworker(s) ({scene})");
    }

    /// <summary>Whether the scene host's game passes the others' taunts on.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // a check's twin switches it off with a patch (it then reads false)
    public static bool PassesTaunts() => true;
}
