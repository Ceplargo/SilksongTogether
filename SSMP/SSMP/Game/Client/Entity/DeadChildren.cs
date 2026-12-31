using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.7.4) A room's script that waits until a holder is empty (GetChildCount) is done in every game once the room's
/// enemies in it died: the courier hides until its Enemies has no child left (Dust_04, Aspid_01). In the game that runs the
/// room a dead enemy is destroyed. In the others its copy dies, at the scene's root, and the original stayed in the holder,
/// off, so the courier hid there for good and that player couldn't finish the wish. The count leaves such an original out.
/// One that fights on behind its copy stays in, as does one the game itself only switches off, or puts back in its folder
/// (the Ward boss's husks). An enemy's own script is left alone: a hive counts the dead wasps it can send out again.
/// Unity-free, so it is tested without the game.
/// </summary>
internal static partial class DeadChildren {
    /// <summary>Whether this child is an enemy's original that the room's game no longer has.</summary>
    /// <param name="enemy">It has, or had, a copy here.</param>
    /// <param name="on">The original is switched on: this game's own.</param>
    /// <param name="copyGone">Its copy died here and is destroyed.</param>
    /// <param name="destroys">Its death destroys it. With no health left it had died before this player came in: no death
    /// was played here, and its copy is only off.</param>
    /// <param name="special">Its death is its own script's.</param>
    /// <param name="hp">The health the room's game last gave it.</param>
    public static bool Gone(bool enemy, bool on, bool copyGone, bool destroys, bool special, int hp) =>
        enemy && !on && (copyGone || destroys && !special && hp <= 0);

    /// <summary>The count a script gets.</summary>
    public static int Left(int children, int gone, bool byEnemy) => byEnemy ? children : children - gone;

    /// <summary>Not inlined: courier_freed's twin skips it, which gives false (the game's own count, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool LeavesOut() => true;
}
