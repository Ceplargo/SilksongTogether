using System.Runtime.CompilerServices;
using SSMP.Util;
using UnityEngine;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7.2) A part of this game's own hero, found once and kept, which the effects of other players are copied from.
/// A quit to the menu destroys the hero with it, so it is looked for again then: ??= does not see that Unity destroyed
/// an object, and until the game was restarted no other player's heal, needle strike or death particles showed.
/// </summary>
internal static class HeroPart {
    /// <summary>The part named so among from's children, kept in <paramref name="kept"/>; null if there is none.</summary>
    public static GameObject? Find(ref GameObject? kept, GameObject from, string name) {
        if (kept is null || (kept == null && LooksAgain())) kept = from.FindGameObjectInChildren(name);
        return kept;
    }

    /// <summary>Not inlined: effects_after_quit's twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool LooksAgain() => true;
}
