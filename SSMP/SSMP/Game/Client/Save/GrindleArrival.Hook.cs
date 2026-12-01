using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

internal static partial class GrindleArrival {
    /// <summary>
    /// After another player's PlayerData bool is set here: when it is grindleChestEncountered, each loaded Grindle still
    /// waiting for an approach starts Rummaging, which sends his own chest QUICK OPEN (open and empty, as in the game
    /// alone) and plays his rummage loop till this hero's noise or alert range sends him off. Any other value returns at
    /// once, before the scan.
    /// </summary>
    public static void Apply(string name, bool value) {
        if (!value || name != Value) return;
        foreach (var fsm in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) {
            if (!Plays(value, name, fsm.gameObject.name, fsm.FsmName, fsm.ActiveStateName)) continue;
            Logger.Info($"(coop) {name} arrived set: {fsm.gameObject.name} starts {Start} here");
            fsm.SetState(Start);
        }
    }
}
