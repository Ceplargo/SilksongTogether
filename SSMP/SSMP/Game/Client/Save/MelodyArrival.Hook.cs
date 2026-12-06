using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Save;

internal static partial class MelodyArrival {
    /// <summary>
    /// After another player's PlayerData bool is set here: when it is HasMelodyArchitect, each loaded Architect's puzzle
    /// still waiting in Wait For Notify gets the game's own CANCEL, as a room loaded with the melody had sends it: Has
    /// Melody takes the scaffold away, sets the cylinders complete and stops their choir, then Has Melody Idle. Any other
    /// value returns at once, before the scan.
    /// </summary>
    public static void Apply(string name, bool value) {
        if (!value || name != Value) return;
        foreach (var fsm in Object.FindObjectsByType<PlayMakerFSM>(FindObjectsSortMode.None)) {
            if (!Cancels(value, name, fsm.gameObject.name, fsm.FsmName, fsm.ActiveStateName)) continue;
            Logger.Info($"(coop) {name} arrived set: {fsm.gameObject.name} gets {Event} here");
            fsm.SendEvent(Event);
        }
    }
}
