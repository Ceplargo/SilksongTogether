using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 hits) A contact between two copies of thrown objects counts once. Moorwing's two sickles clash where they
/// cross (a sickle's Clasher FSM entered by the other's Garmond Tinker), and a clash ends both: the scene host's game
/// sends them back to the pool 0.2 s later, so the pair never meets again. Each copy is placed every frame where the
/// scene host's sickle is reckoned to be, and in the other games the crossing copies' triggers came apart and met again:
/// the copy's Clasher ran a second time 0.04 to 0.12 s after the first, a second clash and camera shake there alone
/// (Looks' report; in 10 of 22 Moorwing rows at lag 50, Dec 7). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class ThrownContacts {
    /// <summary>Whether a copy's FSM takes a trigger that another copy's collider entered: only the first time that
    /// collider entered it while the copy lives.</summary>
    public static bool Takes(bool first) => first || !OncePerPair();

    /// <summary>The switch a twin skips: a copy's FSM takes every such trigger again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool OncePerPair() => true;
}
