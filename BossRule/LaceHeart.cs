using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.1 World, S34) Lace's Silk Heart comes out in every game in her room at the end of her corpse's talk, whoever
/// talked (LaceHeartRule): before, the other game had none, so its player was left in the room while the talker played
/// the memory. The talker's game tells the room as its talk raises SILK HEART APPEAR; each other game raises its own, with
/// or without her corpse there yet, and its corpse dies without a talk of its own. The heart then follows as the Bell
/// Beast's (cutscenes.json silk_heart_lacetower), its +1 given once (HeartGrants). A player who comes in later is told too.
/// The Ward boss's heart (Ward_02) comes out the same way: no corpse, his Boss Scene raises the same event in the scene
/// host's game alone.
/// </summary>
internal static class LaceHeart {
    public const string Prefix = "LaceHeart:";
    private const string Appear = "SILK HEART APPEAR";
    private const string Heart = "Silk Heart", Corpse = "Corpse Lace2(Clone)", Talk = "NPC", Control = "Control";

    /// <summary>Sends a room state to the room's other players; set by the client add-on.</summary>
    public static Action<string, string>? Send;

    private static bool _due;  // another game's heart is out, this game's not brought out yet (its room still loading)
    private static float _nextLook;
    private static readonly List<FsmStateAction> LeftOff = new();  // her corpse is pooled: back on once the room is left

    /// <summary>Harmony prefix on SendEventToRegister.OnEnter: this game's own talk, or the Ward boss's end, brought the heart out.</summary>
    public static void AppearPrefix(SendEventToRegister __instance) {
        if (__instance.eventName?.Value == Appear && Win != null) Send?.Invoke(Room!, Prefix);
    }

    /// <summary>Another game in the room brought the heart out.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // lace_heart's twin skips it
    public static void Echo() {
        _due = true;
        _nextLook = 0f;
    }

    /// <summary>A player came into this room: told if the heart is out here.</summary>
    public static void Joined() {
        if (Win != null && FindFsm(Heart) is { } heart && heart.gameObject.activeInHierarchy) Send?.Invoke(Room!, Prefix);
    }

    /// <summary>Every frame: brings a due heart out once its room part has loaded.</summary>
    public static void Tick() {
        // (NOTES 2808) the room's boss kept out as another player takes the heart: this player's own comes out
        if (HeartRooms.TakeKeptOut() is { } kept && kept == Room) Echo();
        if (!_due && LeftOff.Count == 0) return;
        if (Win is not { } win) {
            _due = false;
            foreach (var action in LeftOff) action.Enabled = true;
            LeftOff.Clear();
            return;
        }

        if (!_due || Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 0.5f;
        if (FindFsm(Heart) is not { } heart) return;
        _due = false;
        var talk = FindFsm(Talk, Corpse);
        var step = LaceHeartRule.Step(heart.gameObject.activeInHierarchy, PlayerData.instance.GetBool(win), talk?.ActiveStateName);
        Debug.Log($"[BossRule] {Room}'s Silk Heart is out in another game: {step} here (her talk: {talk?.ActiveStateName ?? "none"})");
        switch (step) {
            case LaceStep.EndTalk:  // End gives this game's hero back and brings the heart out itself
                if (talk!.GetComponent<PlayMakerNPC>() is { } npc) npc.CloseDialogueBox(true, true, null);
                talk.SetState("End");
                return;
            case LaceStep.Dies:
                if (talk!.GetComponent<Collider2D>() is { } press) press.enabled = false;  // as Talk 1 Start does
                foreach (var action in talk.FsmStates.First(s => s.Name == "End").Actions) {
                    // the talker's hero, HUD and event: this game's hero was never held
                    if (!action.Enabled || action is AwardAchievementProgress) continue;
                    action.Enabled = false;
                    LeftOff.Add(action);
                }
                talk.SetState("Death");
                break;
        }

        if (step != LaceStep.None) EventRegister.SendEvent(Appear);
    }

    /// <summary>Whether this room's heart is out in this game.</summary>
    public static bool IsOut => FindFsm(Heart) is { } heart && heart.gameObject.activeInHierarchy;

    private static string? Room => GameManager.SilentInstance?.sceneName;
    private static string? Win => LaceHeartRule.Win(Room);

    private static PlayMakerFSM? FindFsm(string name, string? parent = null) => RoomScan.All<PlayMakerFSM>(true)
        .Where(f => f.FsmName == Control && f.gameObject.name == name && (parent == null ||
            f.gameObject.activeInHierarchy && f.transform.parent != null && f.transform.parent.name == parent))
        .OrderByDescending(f => f.gameObject.activeInHierarchy).FirstOrDefault();
}
