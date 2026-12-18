using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 sounds B) A followed rock's bounce (FireballProjectile.OnCollisionEnter2D: a terrain touch counts a bounce
/// down, sets its idle timer and plays its bounce sound) comes from the scene host's rock in every game. A copy is placed
/// on its original's path, so it touches the ground at its own moments: in the Dock Foremen's room the host's game played
/// 106 bounces and the friend's 75 (small_fireball_projectile_bounce missing in every order, 2026-12-09_125134-sweep-pair2).
/// Now a copy's own bounce keeps its count and timer but plays no sound, and the scene host's game sends its originals'
/// bounces (PropHits, a PropHit of kind 4), played on the copy. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class RockBounces {
    /// <summary>Other games: whether a rock's own bounce plays no sound (a copy of a followed rock).</summary>
    public static bool CopyMutes(bool copy) => copy && Shares();

    /// <summary>The scene host: whether its rock bounced, from its bounces left before and after the touch.</summary>
    public static bool Bounced(int before, int after) => after < before;

    /// <summary>The switch rock bounces' twin skips (a skipped bool method returns false): each game's copies play their
    /// own bounces again, and the scene host's are not sent.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
