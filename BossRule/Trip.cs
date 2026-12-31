using System.Runtime.CompilerServices;
using UnityEngine;

namespace BossRule;

/// <summary>(0.7.3) A trip's place in this game's boat or submersible script, and whether it takes the others along
/// (<see cref="TripRule"/>).</summary>
internal static class Trip {
    /// <summary>Whether a trip takes the room's other players along.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // trips' twin switches it off with a patch (it then reads false)
    public static bool TakesAlong() => true;

    /// <summary>
    /// (0.7.4) A player who sits in the room's cannon is let go before the trip takes them. The cannon holds the body
    /// kinematic until it fires, and the trip leaves the room first: they arrived without gravity. A bench's own get up
    /// does this for who rests on it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // trips+cannon switches it off with a patch
    public static void LetsGo() {
        if (HeroController.SilentInstance is not { Body.isKinematic: true } hero || PlayerData.instance.atBench) return;
        hero.Body.isKinematic = false;
        Debug.Log("[BossRule] This player, held by something of the room, is let go for the trip");
    }

    /// <summary>The scene its rider picked.</summary>
    public static string Place(PlayMakerFSM fsm) =>
        fsm.FsmVariables.FindFsmString("To Scene")?.Value ?? PlayerData.instance.BayBoatbugTargetScene;

    public static void SetPlace(PlayMakerFSM fsm, string scene) {
        var own = fsm.FsmVariables;
        if (own.FindFsmString("To Scene") is { } to) {
            to.Value = scene;
            var at = FastTravelScenes.GetBaySubTravelLocation(scene);
            own.FindFsmEnum("Target Location").Value = at;
            PlayerData.instance.BaySubmersibleLocation = at;
        } else {
            PlayerData.instance.BayBoatbugTargetScene = scene;
            own.FindFsmString("Door Name").Value = TripRule.BoatDoor(scene);
        }
    }
}
