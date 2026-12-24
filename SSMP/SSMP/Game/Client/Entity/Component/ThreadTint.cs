using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 looks; known-differences row 63) A Black Thread enemy's attack tint, as its copy plays it. The game's own
/// BlackThreadState.ThreadAttackTest fades every sprite of the enemy to black before DoAttack, holds it through the
/// attack's Duration, and fades back over Effects.BlackThreadEnemyAttackTintDuration; a copy plays the scene host's
/// DoAttack alone (<see cref="ThreadAttack"/>), so the friend's Black Thread Skull King stayed pale while the host's
/// was black (probe_bt_tint: 20 of 20 dark spells missing). The copy goes black as the attack comes (the host's fade-in
/// came before its word) and runs the rest. Unity-free, so it is tested without the game.
/// </summary>
internal static class ThreadTint {
    /// <summary>How far the copy's fade back is, 0 (black) to 1, at since seconds after the attack came, for an attack
    /// held hold seconds and a fade of fade seconds; null once it is over (the enemy's own colours and pulse again).
    /// A cancelled attack passes the time it was cancelled as its hold.</summary>
    public static float? Back(float since, float hold, float fade) =>
        since < hold ? 0f : since < hold + fade ? (since - hold) / fade : null;

    /// <summary>Not inlined: a twin skips it, which gives false (the copy's attack with no tint, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
