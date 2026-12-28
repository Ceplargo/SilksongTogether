using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.5 enemies B) The game's own parts that set an enemy's place themselves, turned off on its copy, whose place
/// is the scene host's (PredictiveInterpolation). The Crystal Drifter's AmbientSway sets its local place to where it
/// started plus its sway, at its profile's rate: on the friend's copy it put the copy back about its own start each
/// time, 1 to 3 units off the host's drifter, until SSMP's next placement (PEAK's apart cells, NOTES 752).
/// (0.7.3) And OffscreenCleanup, which HazardRespawnRestore gives each of an airship's crew: it switches its enemy off
/// two screens outside this game's own camera, so a copy was gone for good once its player had been away.
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class CopyMovers {
    /// <summary>Whether a part of this type sets the object's place or hides it itself, and is turned off on a copy.</summary>
    internal static bool Placed(string typeName) => TurnsOff() && typeName is "AmbientSway" or "OffscreenCleanup";

    /// <summary>Not inlined: its check's twin skips it, which gives false (the copy's parts left on, as before 0.5).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool TurnsOff() => true;
}
