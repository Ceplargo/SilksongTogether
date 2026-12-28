using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.3) A PlayParticleEmitterConditional: a particle system its FSM starts and stops as a condition turns, looked
/// at every frame. The Huge Gull's nest dust flies while she stabs or slashes over her nest, a Bay Fisher drips while it is
/// in the air, the captain's sparks need the town's planks. The condition is the scene host's FSM's, so each switch is
/// told to the copies (EntityFsmActions). Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class ParticleSwitches {
    /// <summary>What the copies are told of this frame: true, it starts; false, it stops; null, nothing.</summary>
    /// <param name="wasPlaying">Whether it played before the action's update.</param>
    /// <param name="wanted">The condition.</param>
    /// <param name="told">What was last told in this entry of the state, or null: a stopped system whose last particles
    /// still live is stopped again every frame.</param>
    internal static bool? Told(bool wasPlaying, bool wanted, bool? told) =>
        wasPlaying == wanted || told == false && !wanted || !Follows() ? null : wanted;

    /// <summary>Not inlined: a check's twin skips it, which gives false: no switch is told.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Follows() => true;
}
