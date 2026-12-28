using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) An enemy whose own state machine ends its attack when it hurts a hero. A tiny jelly's Fire bursts on
/// DAMAGED HERO, which its hurt box (DamageHero) sends only in the game of the player it hurt: a copy's state machine
/// is off, so the scene host's jelly flew on through that player. The copy's game sends which box hurt its player, and
/// the scene host's game plays that hit on its own enemy's box. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class HeroHits {
    internal static bool Shares(EntityType type) =>
        type is EntityType.BayJellyTiny or EntityType.BayJellyTinyRecycle or EntityType.BayJellyTinyEgg && Sends();

    /// <summary>Not inlined: a check's twin skips it, which gives false (the scene host is not told).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Sends() => true;
}
