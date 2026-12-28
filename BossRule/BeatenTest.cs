using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (coop, 0.5.1 enemies B) The game's read of a catalog row's "beaten" test (BossBeaten), for a win that sets no
/// PlayerData bool: a quest accepted (QuestManager, as the Saviour's scene's CheckQuestStateV2 reads it), a scene's
/// saved bool (SceneData), and, for the win report only, a BattleScene that has ended.
/// </summary>
internal static class BeatenTest {
    /// <summary>Whether the row is won by what the game has saved (BossCatalog.Candidates: whether its fight is armed).</summary>
    public static bool Saved(BossBeaten b) =>
        (b.Quest != null && QuestManager.GetQuest(b.Quest) is { } quest && (quest.IsAccepted || quest.IsCompleted)) ||
        (b.Saved?.Split(new[] { '/' }, 2) is [var scene, var id] && SceneData.instance != null &&
         SceneData.instance.PersistentBools.TryGetValue(scene, id, out var value) && value.Value);

    /// <summary>Whether the fight is won as the win report sees it (Spectate): saved, its BattleScene ended, or its FSM in its last state.</summary>
    public static bool Ended(BossBeaten b) =>
        Saved(b) || (b.Battle != null && GameObject.Find(b.Battle) is { } go && go.GetComponent<BattleScene>() is { } battle &&
                     Traverse.Create(battle).Field("completed").GetValue<bool>()) ||
        (b.State?.Split('|') is [var name, var fsm, var state] &&
         SceneObjects.Named(name).SelectMany(o => o.GetComponents<PlayMakerFSM>()).Any(f => f.FsmName == fsm && f.ActiveStateName == state));
}
