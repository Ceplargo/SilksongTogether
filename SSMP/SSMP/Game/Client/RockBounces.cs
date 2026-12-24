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

    /// <summary>
    /// (coop, 0.7.1 world) Other games: whether a followed rock's copy that touches lava waits for the scene host's word
    /// to blow up (ThrownComponent.FollowsFireball) instead of the lava's own Break (FireballProjectile.OnTriggerEnter2D).
    /// The copy is placed on the host's path predicted to now; at the host's bounce on a floor's edge its prediction ran
    /// on past the corner into the lava, where it blew up 0.12 s early and 2.9 units below the host's, whose rock bounced
    /// and blew up in the air (the Dock Foremen, Attack Jump Antic, 2026-12-20_232123-sweep). A copy let go (no update
    /// past its prediction) breaks in lava as the game's own.
    /// </summary>
    public static bool CopyWaitsInLava(bool followedCopy, bool lava) => followedCopy && lava && WaitsInLava();

    /// <summary>The switch rock_lava_wait's twin skips (a skipped bool method returns false): a copy breaks in lava by
    /// itself again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsInLava() => true;

    /// <summary>(coop, 0.7.1 world) A copy waiting in the lava (CopyWaitsInLava) stays at the scene host's last place until
    /// the next update, not predicted on: the Dock Foremen's Attack Jump Antic, friend first, the lead's rock broke in the
    /// lava and its copy flew on 1.2 units past it before the blast came (2026-12-21_003122-sweep).</summary>
    public static bool CopyHoldsInLava(float lavaAt, float updateTime) => lavaAt == updateTime && HoldsInLava();

    /// <summary>The switch of CopyHoldsInLava (a twin or a red skips it).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsInLava() => true;
}
