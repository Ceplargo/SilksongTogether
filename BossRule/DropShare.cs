using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.3.21, the project's ruling) One kill gives one item in every game, as in the game alone. An enemy's saved
/// item drop comes out in each game, from the enemy's death there or its copy's, and SSMP sends no save of it (its saved
/// bool is not in SSMP's synced values), so each player could take their own copy: two items for one kill, the item
/// counts adding up (Collectables sync by difference). Two ways make such a drop: the enemy's death FSM (Bone_04's Rock
/// Roller: SetCollectablePickupItemV2 keeps the spawned pickup's saved bool, its id "Rock Roller_item_Rock Rollers"), and
/// PersistentEnemyItemDrop.DropItem (its pickup's saved bool goes; the drop's id is its droppedItemID, saved on take).
/// A spawned pickup with such an id: its take goes to the server (<see cref="DropTakes"/>); the first counts, every
/// other game takes its copy away and keeps the drop's save, as the game alone does after a take; a take that came
/// second gives its item back here. Spawned pickups without one (random enemy drops, breakables) are each game's own.
/// (0.7.2) The pickups whose own FSM adds the item go the same way (state Collect): a vine's Mossberry, which a needle hit
/// drops in each game that sees it (moss_berry_fruit in Tut_01b, Tut_02, Arborium_04 and Weave_03), an Aspid Collector's
/// Mossberry (a PlayerData bool) and Shellwood's Shell Flowers (Nectar Pickup).
/// </summary>
internal static class DropShare {
    /// <summary>Sends this game's take of a drop (scene, id) to the server; null while not connected.</summary>
    public static Action<string, string>? Send;

    // the spawned pickups out, each with its drop id once DropItem named it (a death FSM's keeps its saved bool's)
    private static readonly Dictionary<CollectableItemPickup, string?> Spawned = [];

    // the item of each drop this game took (scene/id): its pickup is gone by the time a lost take comes back
    private static readonly Dictionary<string, SavedItem?> Taken = [];

    /// <summary>Whether drops are shared. Not inlined: drop_once's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>Whether the pickups with their own FSM are shared. Not inlined: berry_once's twin switches it off with a patch.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SharesPickups() => true;

    /// <summary>After an FSM gave this player an item: a take, if the FSM is a pickup's (not a talk's or a machine's gift).</summary>
    public static void CollectPostfix(CollectableItemCollect __instance, CollectableItem item) {
        if (SharesPickups() && __instance.Fsm.FsmComponent is { } pickup && KeyOf(pickup) is { } key) Took(key.Scene, key.Id, item);
    }

    /// <summary>What remembers that this pickup was taken: a PlayerData bool (no scene), or the saved bool of the fruit it
    /// fell from or its own; null when the FSM is no such pickup's.</summary>
    private static (string Scene, string Id)? KeyOf(PlayMakerFSM pickup) {
        if (pickup.FsmName != "Control" || pickup.Fsm.GetState("Collect") == null) return null;
        if (pickup.FsmVariables.FindFsmString("PD Bool")?.Value is { Length: > 0 } flag) return ("", flag);
        var fruit = pickup.FsmVariables.FindFsmGameObject("Fruit Parent")?.Value;
        return (fruit ? fruit! : pickup.gameObject).TryGetComponent<PersistentBoolItem>(out var saved)
            ? (saved.ItemData.SceneName, saved.ItemData.ID) : null;
    }

    /// <summary>Another game took this pickup: the one here goes, off its enemy too, whose death would still drop it; a
    /// vine whose berry still hangs is as the room loads it with the berry taken.</summary>
    private static void ClearPickup(string scene, string id) {
        foreach (var fsm in UnityEngine.Object.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (KeyOf(fsm) == (scene, id)) {
                fsm.transform.SetParent(null);
                fsm.gameObject.SetActive(false);
                Debug.Log($"[BossRule] Another game took the pickup {id} {scene}: {fsm.name} here goes");
            } else if (fsm.name == id && fsm.gameObject.scene.name == scene && fsm.ActiveStateName == "Idle" &&
                       fsm.FsmVariables.FindFsmGameObject("Fruit") != null) {
                fsm.SetState("Activated");
            }
        }
    }

    /// <summary>After a pickup is given its item: a spawned one is watched for its take.</summary>
    public static void SetItemPostfix(CollectableItemPickup __instance) {
        try {
            if (Spawned.ContainsKey(__instance)) {  // a pooled pickup out again: its id is told anew
                Spawned[__instance] = MorselShare.Next();
                return;
            }
            if (!__instance.name.EndsWith("(Clone)")) return;  // placed in the room: SSMP keeps its save
            Spawned.Keys.Where(p => !p).ToList().ForEach(p => Spawned.Remove(p));
            Spawned[__instance] = MorselShare.Next();
            var pickup = __instance;
            pickup.OnPickup.AddListener(() => Took(pickup));
        } catch (Exception e) {
            Debug.LogWarning($"[BossRule] A spawned pickup is not watched: {e.GetBaseException().Message}");
        }
    }

    /// <summary>After PersistentEnemyItemDrop dropped its item: the new pickup's drop id is its droppedItemID.</summary>
    public static void DropItemPostfix(PersistentEnemyItemDrop __instance) {
        var id = Traverse.Create(__instance).Field("droppedItemID").GetValue<string>();
        foreach (var pickup in Spawned.Keys.Where(p => p && Spawned[p] == null && !Saved(p)).ToList()) {
            Spawned[pickup] = id;
        }
    }

    private static bool Saved(CollectableItemPickup pickup) =>
        pickup.GetComponent<PersistentBoolItem>() is { } saved && !string.IsNullOrEmpty(saved.ItemData.ID);

    /// <summary>The drop's id: its saved bool's (a death FSM's), the droppedItemID DropItem gave it, or its body's
    /// (BodyShare: the pins on a chunk of one); else null.</summary>
    private static string? IdOf(CollectableItemPickup pickup) {
        if (Saved(pickup)) return pickup.GetComponent<PersistentBoolItem>().ItemData.ID;
        if (!Spawned.TryGetValue(pickup, out var id)) return null;
        var chunk = pickup.transform.parent;
        return (chunk && BodyShare.Shares() ? BodyShare.IdOf(chunk.gameObject) : null) ?? id;
    }

    private static void Took(CollectableItemPickup pickup) {
        if (Shares() && IdOf(pickup) is { } id) {
            Took(BodyRule.Is(id) ? "" : pickup.gameObject.scene.name, id, Traverse.Create(pickup).Field("item").GetValue<SavedItem>());
        }
    }

    public static void Took(string scene, string id, SavedItem? item) {
        if (Send == null) return;
        Taken[scene + "/" + id] = item;
        Debug.Log($"[BossRule] Took the drop {id} in {scene}");
        Send(scene, id);
    }

    /// <summary>A take from the server: another game's first take (its copy here goes, its save kept), or this game's
    /// take that came second (its item given back).</summary>
    public static void Received(DropTaken packet) {
        if (!Shares()) return;
        if (packet.Lost) {
            Taken.TryGetValue(packet.Scene + "/" + packet.Id, out var item);
            var counted = Counted(item);
            foreach (var collectable in counted) collectable.Take(1, false);
            if (item is FullQuestBase quest) {  // its Get counted the quest once more too; SSMP adds CompletedCount
                var quests = PlayerData.instance.QuestCompletionData;
                var completion = quests.GetData(quest.name);
                completion.CompletedCount = Math.Max(0, completion.CompletedCount - 1);
                quests.SetData(quest.name, completion);
                QuestManager.IncrementVersion();
            }
            if (counted.Count > 0 || item is FullQuestBase) {
                Debug.Log($"[BossRule] Another game took the drop {packet.Id} first: {item} given back here " +
                          $"({string.Join(", ", counted.Select(c => c.name))})");
            } else {
                Debug.LogWarning($"[BossRule] Another game took the drop {packet.Id} first; {item} is kept (not a count)");
            }
            return;
        }

        if (BodyShare.Received(packet.Id)) {
            foreach (var pickup in Spawned.Keys.Where(p => p && IdOf(p) == packet.Id).ToList()) {
                Spawned.Remove(pickup);
                pickup.OnPickup.Invoke();  // its chunk goes too, as after a take
                pickup.gameObject.Recycle();
                Debug.Log($"[BossRule] Another game took the item on a body ({packet.Id}): it goes here");
            }

            return;
        }

        if (packet.Scene != "") {  // a pickup remembered by a PlayerData bool: SSMP shares that
            SceneData.instance.PersistentBools.SetValue(new PersistentItemData<bool> {
                ID = packet.Id, SceneName = packet.Scene, Value = true
            });
        }

        foreach (var pickup in Spawned.Keys.Where(p => p && p.gameObject.scene.name == packet.Scene && IdOf(p) == packet.Id)
                     .ToList()) {
            Spawned.Remove(pickup);
            pickup.gameObject.Recycle();  // back to the pool it came from, or destroyed
            Debug.Log($"[BossRule] Another game took the drop {packet.Id}: its copy here goes");
        }

        if (SharesPickups()) ClearPickup(packet.Scene, packet.Id);
    }

    /// <summary>The counted items a take added: a collectable itself, or a quest's target counters (its Get adds one to
    /// each, and one to its own CompletedCount, taken back above).</summary>
    private static List<CollectableItem> Counted(SavedItem? item) => item switch {
        CollectableItem collectable => [collectable],
        FullQuestBase quest => quest.Targets.Select(t => t.Counter).OfType<CollectableItem>().ToList(),
        _ => []
    };

    /// <summary>A lost connection: the drops left out stay this game's.</summary>
    public static void Reset() {
        Spawned.Clear();
        Taken.Clear();
    }
}
