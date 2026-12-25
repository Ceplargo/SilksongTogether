using System.Runtime.CompilerServices;

namespace SSMP.Animation.Effects;

/// <summary>
/// (coop, 0.7.2) While Flea Brew works, the game plays a swing faster by its crest's own number: the slash, and its box
/// with it (NailSlash.PlaySlash), and the hero's clip (HeroAnimationController). A copy of the swing plays as fast.
/// </summary>
internal static class QuickSwing {
    /// <summary>The twin's switch (quick_swings): false plays every copied swing at the plain speed.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;

    /// <summary>How many times its plain speed a copied slash, or its player's clip, plays.</summary>
    /// <param name="quick">Whether it was swung under Flea Brew.</param>
    /// <param name="affected">Whether the game speeds this one up at all (NailSlash.isAffectedByQuickening, or
    /// <see cref="SpeedsBody"/>).</param>
    /// <param name="crestSpeed">The crest's number (HeroControllerConfig.QuickAttackSpeedMult).</param>
    public static float Of(bool quick, bool affected, float crestSpeed) =>
        quick && affected && Follows() ? crestSpeed : 1f;

    /// <summary>
    /// Whether the game speeds up the hero's clip of a swing too: only the ones HeroAnimationController plays, so no dash
    /// attack, and a down slash only where the crest has a plain one (the Shaman's DownSlash clip is its crest's own move).
    /// </summary>
    public static bool SpeedsBody(AnimationClip clip, bool plainDownSlash) => clip switch {
        AnimationClip.Slash or AnimationClip.SlashAlt or AnimationClip.UpSlash or AnimationClip.WallSlash => true,
        AnimationClip.DownSlash or AnimationClip.DownSlashAlt => plainDownSlash,
        _ => false
    };
}
