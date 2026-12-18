using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 looks, Task 7) A copy's replayed SetParticleEmission with resetOnExit goes back once the scene host's FSM
/// leaves the state, as the game's action does on its exit. The Savage Beastfly's Charge, Stomp and Stomp R turn its
/// Pt Charge on with resetOnExit; the replay turned the copy's on and never off, so the friend's copy trailed charge dust
/// for the rest of the fight (Ant_19: live in 14 of 14 samples against the host's 5). Unity-free, so SSMP.Tests
/// compiles it.
/// </summary>
internal static class EmissionResets {
    /// <summary>The emission the copy's particle system gets when the host's FSM leaves the state, or null for none.</summary>
    internal static bool? OnExit(bool resetOnExit, bool emission) =>
        resetOnExit && ResetsOnExit() ? !emission : null;

    /// <summary>Not inlined: charge_dust's twin skips it, which gives false: no reset, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool ResetsOnExit() => true;
}
