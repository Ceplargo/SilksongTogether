using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3) The game side of <see cref="MansionBoardRule"/>, in the mansion alone. The game whose player hands the wish in
/// tells the room as its script puts the boards up, and the others put up their own by the same actions, once their save
/// has the wish done. A catch hung on the boards needs no word: the save brings it as it is hung, and each game hangs its
/// own by the game's own call. The talk, the fade to black and the gifts stay with the player who hands in.
/// </summary>
internal static class MansionBoards {
    public const string Up = "boards";
    private const float LookEvery = 0.25f;

    private static readonly AccessTools.FieldRef<ReelbugBoardOwner, ReelbugHangingBoard[]> Boards =
        AccessTools.FieldRefAccess<ReelbugBoardOwner, ReelbugHangingBoard[]>("hangingBoards");
    private static readonly AccessTools.FieldRef<ReelbugHangingBoard, SpriteRenderer> Picture =
        AccessTools.FieldRefAccess<ReelbugHangingBoard, SpriteRenderer>("reelbugSprite");

    private static readonly HashSet<string> Tried = new();
    private static bool _told;
    private static float _nextLook;
    private static string _was = "";

    /// <summary>The switch npc_places+boards turns off: the others see them at the room's next load, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>The switch npc_places+twice turns off: a hand-in that paid nothing waits for good, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool GoesOn() => true;

    /// <summary>After RespondToCurrencyCounterEvents begins to wait for the counter (MansionBoardRule.NothingPaid).</summary>
    public static void CounterPostfix(RespondToCurrencyCounterEvents __instance) {
        var fsm = __instance.Fsm;
        if (!MansionBoardRule.NothingPaid(fsm.GameObjectName, __instance.State.Name, fsm.GetFsmInt("Reward Count").Value) || !GoesOn()) return;
        Debug.Log("[BossRule] The attendant had no catch left to pay for: the talk goes on");
        fsm.Event(__instance.Response);
    }

    public static void NewRoom() {
        Tried.Clear();
        (_told, _nextLook, _was) = (false, 0, "");
    }

    /// <summary>Another player's game in this room put them up.</summary>
    public static void Told() => _told = true;

    public static void Tick(PlayMakerFSM attendant, Action<string> say) {
        var state = attendant.ActiveStateName;
        if (state == MansionBoardRule.PutsUp && _was != state) say(Up);
        _was = state;
        if (Time.unscaledTime < _nextLook || !MansionBoardRule.Loaded(state) || !Shares()) return;
        _nextLook = Time.unscaledTime + LookEvery;
        if (attendant.FsmVariables.GetFsmGameObject("Board Group 2")?.Value is not { } second ||
            !attendant.TryGetComponent<ReelbugBoardOwner>(out var owner)) return;
        var save = PlayerData.instance;
        if (_told && MansionBoardRule.GoUp(_told, save.BayMansionAttendantQuestComplete, second.activeSelf, state)) PutUp(attendant);
        var handedIn = save.ReelbugsDeposited.GetValidNames(d => d.IsDeposited);
        if (handedIn.Count == 0) return;
        var boards = Boards(owner).Where(b => b && b.gameObject.activeInHierarchy).ToList();
        if (boards.Count == 0) return;
        var hung = boards.Where(b => b.CurrentReelbug && Picture(b) is { } picture && picture.gameObject.activeSelf)
            .Select(b => b.CurrentReelbug.GetCollectibleReelbug()).Where(c => c).Select(c => c.name).ToList();
        foreach (var name in MansionBoardRule.ToHang(handedIn, hung, Tried)) owner.DoNewItemDeposit(name);
    }

    // the script's own actions, less its waits and its fade to black, which hide it from the player who hands in
    private static void PutUp(PlayMakerFSM attendant) {
        var state = attendant.FsmStates.First(s => s.Name == MansionBoardRule.PutsUp);
        foreach (var action in state.Actions.Where(a => a.GetType().Name is "ActivateGameObject" or "CallMethodProper" or "PlayAudioEvent")) {
            action.Init(state);
            action.OnEnter();
        }

        Debug.Log("[BossRule] The attendant's boards put up as in another player's game");
    }
}
