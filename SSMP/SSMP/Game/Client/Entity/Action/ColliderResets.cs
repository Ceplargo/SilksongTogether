using System.Runtime.CompilerServices;
using SSMP.Game.Client.Entity.Component;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 looks) A copy's replayed SetCollider or SetPolygonCollider with resetOnExit goes back once the scene host's
/// FSM leaves the state, as the game's action does on its exit. Lace's RapidSlash Loop has her MultiHit out for 0.65 s; the
/// copy's stayed out after it, and it caught and held the friend's hero 1 s after the slash (Bone_East_12). Sister
/// Splinter's Slam Pos, Roar Pos and Spike Pos turn her RoofShaker Idle on for half a second; the copy's stayed on until a
/// later state's own switch, so the ceiling vines above her went on shaking in the friend's game (Shellwood_18).
/// Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class ColliderResets {
    /// <summary>The state the copy's collider gets when the host's FSM leaves the state, or null for none. An entity's own
    /// collider (<paramref name="followed"/>) has none: ColliderComponent already sends each change of it.</summary>
    internal static bool? OnExit(bool resetOnExit, bool active, bool followed) =>
        resetOnExit && !followed && ResetsOnExit() ? !active : null;

    /// <summary>Whether the reset waits: it switches the collider off (<paramref name="back"/> false) and no physics step
    /// has run since it went on, so its on and off came to this game together (ShortBox: Seth's slashes are out for
    /// 0.02 s). It goes off once one has.</summary>
    internal static bool Waits(bool back, float onAt, float fixedNow) =>
        !back && ShortBox.HoldsOff(onAt, fixedNow);

    /// <summary>Not inlined: collider_reset's twin skips it, which gives false: no reset, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool ResetsOnExit() => true;
}
