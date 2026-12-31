using System.Runtime.CompilerServices;
using HarmonyLib;
using SSMP.Api.Client;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4418) A Wraith's charge box takes the hero of its own game by itself: its Detect Grab is an FSM of its own,
/// which SSMP leaves on in its copy, and only the Wraith's Control lets go again, which is off there. A player whose game
/// does not run the room was held with no end. So the copy's Detect Grab is off from the moment SSMP makes the copy; the
/// original's stays on, for the game that runs the room or takes it over.
/// shortcut: a Wraith holds only the player whose game runs the room; a hold for the others is FlyGrabs' way (0.7.5).
/// </summary>
internal static class WraithGrabs {
    // what SSMP's Entity takes off each copy it makes; not its constructor: a patch there renames its line in every stack trace
    public static void Apply(Harmony harmony) => harmony.Patch(
        AccessTools.Method(typeof(ClientAddon).Assembly.GetType("SSMP.Game.Client.Entity.EntityInitializer", true), "RemoveClientTypes"),
        postfix: new HarmonyMethod(typeof(WraithGrabs), nameof(MadePostfix)));

    /// <summary>The switch wraith_grab's twin turns off (a skipped bool method returns false): the copy takes the hero.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LeavesHero() => true;

    public static void MadePostfix(GameObject gameObject) {
        if (!WraithGrab.Is(gameObject.name) || !LeavesHero()) return;
        foreach (var fsm in gameObject.GetComponentsInChildren<PlayMakerFSM>(true)) {
            if (fsm.name == WraithGrab.Box && fsm.FsmName == WraithGrab.Takes) fsm.enabled = false;
        }
    }
}
