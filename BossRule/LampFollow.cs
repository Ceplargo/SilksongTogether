using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRule;

/// <summary>
/// (0.7 looks, an easy small difference of 0.6.0's notes; known differences: 0.5 World B's PEAK and WEAVER_SHRINE
/// walks, NOTES 719) A weaver heat lamp (Peak_01 to Peak_08b, Weave_02, Weave_13) lights, with its glow and its
/// weaver_lamp_enter sound, as a body comes into its appear trigger, and goes dark with weaver_lamp_exit as the last one
/// leaves (WeaverHeatLamp.OnAppearTriggerState). Another player's copy never sets off that trigger, so a lamp lit on one
/// screen stayed dark and silent on the other. The game where a hero came in or left tells the room; each other game's
/// lamp is lit while a hero is in it in any game (LampWords.Step). The lamp changes no saved value and no hero.
/// </summary>
internal static class LampFollow {
    public const string Prefix = "Lamp:";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private static bool _echoing;
    private static string? _room;

    /// <summary>(0.7.2) This room loads again under its own name (RoomAgain): a new room to this follow.</summary>
    public static void LeftRoom() => _room = null;


    // the lamps another game's hero is in, by path. shortcut: one set for all the other games, so with three or more
    // players one leaving dims a lamp another other player still stands in; upgrade to a set per player if it shows
    private static readonly HashSet<string> OtherInside = new();

    private static readonly MethodInfo Change = AccessTools.Method(typeof(WeaverHeatLamp), "OnAppearTriggerState");
    private static readonly AccessTools.FieldRef<WeaverHeatLamp, TrackTriggerObjects> Trigger =
        AccessTools.FieldRefAccess<WeaverHeatLamp, TrackTriggerObjects>("appearTrigger");
    private static readonly AccessTools.FieldRef<WeaverHeatLamp, bool> Lit =
        AccessTools.FieldRefAccess<WeaverHeatLamp, bool>("isInside");

    /// <summary>
    /// Harmony prefix on WeaverHeatLamp.OnAppearTriggerState: this game's own hero came in or left. Told to the room; the
    /// lamp changes here only as LampWords.Step says (another game's hero may hold it lit).
    /// </summary>
    public static bool ChangePrefix(WeaverHeatLamp __instance, bool isInside) {
        if (_echoing) return true;
        var room = GameManager.SilentInstance?.sceneName;
        if (room == null) return true;
        NewRoom(room);
        var path = PathOf(__instance.transform);
        Send?.Invoke(room, Prefix + LampWords.Word(path, isInside));
        return LampWords.Step(Lit(__instance), isInside, OtherInside.Contains(path)) != LampStep.None;
    }

    /// <summary>Another game's hero came into a lamp or left it: this game's lights or goes dark as the step says.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // lamp_follow's twin skips it
    public static void Echo(string word) {
        if (LampWords.Parse(word) is not { } w) return;
        NewRoom(GameManager.SilentInstance?.sceneName);
        if (w.Inside) OtherInside.Add(w.Path);
        else OtherInside.Remove(w.Path);
        var lamp = Find(w.Path);
        if (lamp == null || !lamp.isActiveAndEnabled) return;
        var own = Trigger(lamp) is { } trigger && trigger.IsInside;
        var step = LampWords.Step(Lit(lamp), own, w.Inside);
        if (step == LampStep.None) return;
        Debug.Log($"[BossRule] Lamp by the room: {w.Path} {step}");
        _echoing = true;
        try {
            Change.Invoke(lamp, [step == LampStep.Light]);
        } finally {
            _echoing = false;
        }
    }

    /// <summary>
    /// A player came into this room: it gets the lamps this game's hero is in now. A word sent before it came was never
    /// its to hear (a room word goes to the room's players), so its lamp went dark as its own hero left one while this
    /// game's hero still stood in it, with its exit sound (Peak_04d friend first, the friend's hero in at its door before
    /// the host's game came: run 2026-12-11_001052-world, weaver_lamp_exit 1 of 2 at each door).
    /// </summary>
    public static void Joined() {
        var room = GameManager.SilentInstance?.sceneName;
        if (room == null || Send == null) return;
        foreach (var lamp in Lamps())
            if (Trigger(lamp) is { } trigger && trigger.IsInside)
                Send(room, Prefix + LampWords.Word(PathOf(lamp.transform), true));
    }

    private static void NewRoom(string? room) {
        if (room == _room) return;
        _room = room;
        OtherInside.Clear();
    }

    private static WeaverHeatLamp? Find(string path) {
        foreach (var l in Lamps())
            if (PathOf(l.transform) == path) return l;
        return null;
    }

    private static IEnumerable<WeaverHeatLamp> Lamps() {
        for (var i = 0; i < SceneManager.sceneCount; i++) {
            var s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded || s.name == "DontDestroyOnLoad") continue;
            foreach (var root in s.GetRootGameObjects())
            foreach (var l in root.GetComponentsInChildren<WeaverHeatLamp>(true))
                yield return l;
        }
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
