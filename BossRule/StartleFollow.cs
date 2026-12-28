using System;
using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using static BossRule.StartleRule;

namespace BossRule;

/// <summary>
/// (0.7.2, NOTES 3462) Garmond beaten, or after a fight he helped in, is startled in every game in the room by a noise any
/// player there makes (a hard landing). His talk's script runs in each game, on SSMP's copy too, but each heard its own
/// hero's noises alone. The game whose noise took him out of his Idle tells the room; the others startle him the same way.
/// A copy's script also leaves out its waits for the body's clips (<see cref="StartleRule.LeavesOut"/>).
/// </summary>
internal static class StartleFollow {
    public const string Prefix = "Startle:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    /// <summary>Harmony prefix on NoiseResponder.OnNoiseStarted: this game heard a noise.</summary>
    public static void NoisePrefix(NoiseResponder __instance, PlayMakerFSM ___eventTarget) {
        if (!Is(BodyOf(__instance), __instance.name) || ___eventTarget == null || ___eventTarget.ActiveStateName != Waits ||
            GameManager.SilentInstance?.sceneName is not { } room) return;
        Send?.Invoke(room, Prefix + __instance.name);
    }

    /// <summary>Another game's noise startled him: he is startled here too, unless he is busy (a talk, his own startle).</summary>
    public static void Echo(string npc) {
        if (!Follows()) return;
        var fsm = UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)
            .FirstOrDefault(f => f.name == npc && f.FsmName == StartleRule.Fsm && Is(BodyOf(f), npc));
        if (fsm == null || fsm.ActiveStateName != Waits) return;
        Debug.Log($"[BossRule] {fsm.transform.parent.name}/{npc}: startled by a noise in another game");
        fsm.SendEvent(Startled);
    }

    /// <summary>Harmony postfix on NoiseResponder.OnEnable: a copy of him comes out to talk to.</summary>
    public static void OutPostfix(NoiseResponder __instance) {
        if (BodyOf(__instance) == Copy && Is(Copy, __instance.name) && Follows()) __instance.StartCoroutine(Free(__instance));
    }

    // a frame on, once its script has started
    private static IEnumerator Free(NoiseResponder npc) {
        yield return null;
        if (npc.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == StartleRule.Fsm) is not { } fsm) yield break;
        LeaveOutWaits(fsm);
    }

    /// <summary>A talk on a copied body no longer waits for the body's clips.</summary>
    public static void LeaveOutWaits(PlayMakerFSM talk) {
        foreach (var action in talk.FsmStates.SelectMany(s => s.Actions)) {
            if (LeavesOut(BodyOf(talk), action.GetType().Name)) action.Enabled = false;
        }
    }

    private static string? BodyOf(Component npc) => npc.transform.parent is { } body && body != null ? body.name : null;

    /// <summary>Whether he follows the other games' noises. Not inlined: copy_talk+startle's twin skips it (it then reads
    /// false).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
