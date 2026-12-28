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
/// </summary>
internal sealed class TrapdoorHold : MonoBehaviour {
    private static readonly AccessTools.FieldRef<Trapdoor, TrackTriggerObjects> Zone =
        AccessTools.FieldRefAccess<Trapdoor, TrackTriggerObjects>("cannotCloseTrigger");
    private static readonly AccessTools.FieldRef<Trapdoor, bool> StartsOver =
        AccessTools.FieldRefAccess<Trapdoor, bool>("resetCloseCounter");

    private Trapdoor _door = null!;
    private Collider2D[] _zone = [];

    /// <summary>Harmony postfix on Trapdoor.OnEnable.</summary>
    public static void EnablePostfix(Trapdoor __instance) {
        if (!Zone(__instance) || __instance.GetComponent<TrapdoorHold>()) return;
        var hold = __instance.gameObject.AddComponent<TrapdoorHold>();
        hold._door = __instance;
        hold._zone = Zone(__instance).GetComponents<Collider2D>();
    }

    private void Update() {
        if (_door.IsOpen && Holds(_zone)) StartsOver(_door) = true;
    }

    /// <summary>Whether another player in this room stands in the zone.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // trapdoor_follow's twin skips it
    private static bool Holds(Collider2D[] zone) => HiddenAreas.Inside(zone);
}
