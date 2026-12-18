using System.Collections.Generic;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace BossRule;

/// <summary>(0.7 sounds A) PlateClears' rule on a trap plate's GetDistance (its private DoGetDistance, run on enter and
/// each frame).</summary>
internal static class PlateClear {
    private static readonly List<GameObject> Others = [];
    private static readonly List<float> Distances = [];

    public static void Postfix(GetDistance __instance) {
        var fsm = __instance.Fsm;
        // the FSM's name and state first: the owner's name (a new string on each read) only on a plate's wait
        if (fsm == null || !PlateClears.InState(fsm.Name, fsm.ActiveStateName) || __instance.storeResult == null ||
            fsm.GameObject == null || !PlateClears.IsPlate(fsm.GameObject.name)) {
            return;
        }

        var plate = fsm.GetOwnerDefaultTarget(__instance.gameObject);
        if (plate == null || HiddenAreas.Friends == null) return;
        Others.Clear();
        HiddenAreas.Friends(Others);
        Distances.Clear();
        foreach (var other in Others) {
            if (other != null) Distances.Add(Vector3.Distance(plate.transform.position, other.transform.position));
        }

        __instance.storeResult.Value = PlateClears.Nearest(__instance.storeResult.Value, Distances);
    }
}
