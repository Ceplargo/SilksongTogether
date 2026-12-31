using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (0.7.3, NOTES 3646) A trapdoor or ship's hatch stays open while another player stands in it. The game shuts one
/// closeWaitTime after its own hero has left its cannotCloseTrigger; each game sees only its own hero there, so the lid
/// shut across the other player, with a sound and shake that player's game never had. On each such trapdoor
/// (BossRulePlugin's OnEnable patch): while another player's copy is in that zone the close clock starts over, as for
/// this game's own hero, so every game shuts it as the last player leaves.
/// (0.7.4) So it does while this game's own script wants it open (OpenDoorCustom, until its CloseDoorCustom): the game reads
/// that only as an opening begins, so one another game's word had begun a few ms before shut again (<see cref="KeepsOpened"/>).
/// </summary>
internal sealed class TrapdoorHold : MonoBehaviour {
    private static readonly AccessTools.FieldRef<Trapdoor, TrackTriggerObjects> Zone =
        AccessTools.FieldRefAccess<Trapdoor, TrackTriggerObjects>("cannotCloseTrigger");
    private static readonly AccessTools.FieldRef<Trapdoor, bool> StartsOver =
        AccessTools.FieldRefAccess<Trapdoor, bool>("resetCloseCounter");
    private static readonly AccessTools.FieldRef<Trapdoor, bool> Custom =
        AccessTools.FieldRefAccess<Trapdoor, bool>("isCustomOpened");

    private Trapdoor _door = null!;
    private Collider2D[] _zone = [];

    /// <summary>Harmony postfix on Trapdoor.OnEnable.</summary>
    public static void EnablePostfix(Trapdoor __instance) {
        if (__instance.GetComponent<TrapdoorHold>()) return;
        var hold = __instance.gameObject.AddComponent<TrapdoorHold>();
        hold._door = __instance;
        if (Zone(__instance)) hold._zone = Zone(__instance).GetComponents<Collider2D>();
    }

    private void Update() {
        if (_door.IsOpen && (Custom(_door) && KeepsOpened() || Holds(_zone))) StartsOver(_door) = true;
    }

    /// <summary>
    /// Whether a hatch this game's own script opened to stay open does so when another game's word opened it first. Not
    /// inlined: arena_hatch+stays skips it, and Arborium_07's hatch shuts on the friend after the win.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool KeepsOpened() => true;

    /// <summary>Whether another player in this room stands in the zone.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // trapdoor_follow's twin skips it
    private static bool Holds(Collider2D[] zone) => HiddenAreas.Inside(zone);
}
