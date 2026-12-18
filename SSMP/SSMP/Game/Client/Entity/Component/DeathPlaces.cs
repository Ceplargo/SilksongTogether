using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits, fix order 4(c)) A copied SimulateDeath plays where the scene host's enemy died. The Moss Mothers'
/// summoned crawler runs Crush Death (its death sound and SimulateDeath), Die (its renderer off) and Dormant (to x -100)
/// in one frame. The scene host's game emits the effects before the move; a copy enters Die and Dormant before SSMP
/// applies the replayed SimulateDeath, so the friend's Death Pt, blood and steam came out at (-100, y) (1062 of 2508
/// crawler death effects in the friend's game, 2 of 2482 in the host's; 2026-12-12_125533-sweep-pair4). The scene host's
/// game sends its enemy's place with the action; a copy emits its effects from there. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class DeathPlaces {
    /// <summary>Whether a copy's death effects come from the scene host's place: one was sent.</summary>
    public static bool FromHostPlace(bool sent) =>
        sent && AtHostPlace();

    /// <summary>The switch the twin skips (a skipped bool method returns false): the copy's own place, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool AtHostPlace() => true;
}
