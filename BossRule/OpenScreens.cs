using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.2) What this game's player has open as another player's cutscene takes them along: the inventory, a talk with its
/// yes/no question. Alone, no scene starts over one. An open inventory stops this game's time, so the Citadel's
/// gate never finished opening and the player stayed behind; a talk ended by the room change asked its question in the
/// next room ("Insert Rosaries?", the map machine's). No room these scenes take a player along in has a shop they can
/// stand in: the caravan's at that gate stands on the gate's own trigger (NOTES 3414).
/// </summary>
internal static class OpenScreens {
    // a talk goes on as its box closes (its text's end asks its question, a "no" can have an answer): closed till then
    private const float WindowS = 5f;

    private static readonly AccessTools.FieldRef<YesNoBox, Action?> CurrentNo =
        AccessTools.FieldRefAccess<YesNoBox, Action?>("currentNo");
    private static readonly AccessTools.FieldRef<DialogueBox, bool> Running =
        AccessTools.FieldRefAccess<DialogueBox, bool>("isDialogueRunning");
    private static readonly AccessTools.FieldRef<DialogueBox, bool> Ended =
        AccessTools.FieldRefAccess<DialogueBox, bool>("conversationEnded");

    private static InteractableBase? _talk;
    private static Action? _answered;
    private static float _until;

    /// <summary>All of it closed, as this player would: the question answered no. Before the scene takes the
    /// hero, which the talk no longer gives back. A talk with the cutscene's own object (<paramref name="scene"/>: the
    /// tuning fork's) closes once only: what that object opens next is the cutscene's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // cutscene_follow+open switches it off with a patch
    public static void Close(GameObject scene) {
        CloseInventory();
        _talk = null;
        if (InteractManager.BlockingInteractable is not { } talk || talk == null || PlayerData.instance.atBench) return;
        Debug.Log($"[BossRule] The talk with {talk.name} here gives way to another player's cutscene");
        (_talk, _answered, _until) = (talk, null, Time.unscaledTime + WindowS);
        CloseTalk();
        if (talk.transform.IsChildOf(scene.transform)) _talk = null;
        // InteractableBase.EnableInteraction gives control back only to the hero this still names
        InteractManager.BlockingInteractable = null;
    }

    /// <summary>A talk's yes/no question answered no. The game's own DialogueYesNoBox.ForceClose gives the last answer
    /// that box had, a yes too.</summary>
    public static void AnswerNo() {
        foreach (var box in UnityEngine.Object.FindObjectsByType<DialogueYesNoBox>(FindObjectsSortMode.None)) box.SelectNo();
    }

    /// <summary>The inventory closed, as a room change closes it.</summary>
    public static void CloseInventory() {
        if (PlayerData.instance is { isInventoryOpen: true }) GameManager.instance.inventoryFSM.SendEvent("INVENTORY CANCEL");
    }

    /// <summary>Once per frame: what the closed talk opens next is closed too, for <see cref="WindowS"/> seconds.</summary>
    public static void Tick() {
        if (_talk is null) return;
        if (Time.unscaledTime > _until) {
            _talk = null;
            return;
        }

        CloseTalk();
    }

    private static void CloseTalk() {
        foreach (var box in UnityEngine.Object.FindObjectsByType<YesNoBox>(FindObjectsSortMode.None)) {
            if (CurrentNo(box) is not { } no || no == _answered) continue;
            _answered = no;
            box.SelectNo();
        }

        foreach (var box in UnityEngine.Object.FindObjectsByType<DialogueBox>(FindObjectsSortMode.None)) {
            if (!Running(box) || Ended(box)) continue;
            // the game's own way when a hit breaks a talk off (InteractManager.OnHeroInterrupted)
            if (_talk is PlayMakerNPC { IsRunningDialogue: true } npc && npc != null) npc.ForceEndDialogue();
            else DialogueBox.EndConversation();
        }
    }
}
