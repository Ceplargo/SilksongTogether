using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7 looks, C9) A Translate whose object is a particle system other than the entity's own body: an effect the
/// FSM slides while it emits. The Last Judge's Stomp Flame Antic places Pt Stomp AnticL and AnticR at her feet, plays
/// them and slides them apart along her floor (two Translates, every frame); their dust comes from that move, so the
/// copy, which placed and played them but sent no Translate, showed none in the friend's game. The entity's own body
/// is followed from the scene host's game, so its Translates stay unsent. Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class ParticleMoves {
    /// <summary>Whether a Translate is sent to the copies: it moves a particle system that is not the entity's body.</summary>
    internal static bool Sends(bool movesParticles, bool movesItsBody) =>
        movesParticles && !movesItsBody && MovesOnCopies();

    /// <summary>Not inlined: stomp_dust's twin skips it, which gives false: no Translate is sent.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool MovesOnCopies() => true;
}
