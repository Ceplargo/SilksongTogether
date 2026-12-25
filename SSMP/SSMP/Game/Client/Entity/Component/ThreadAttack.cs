using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.6 enemies B, Task 9) A Black Thread enemy's extra attack, as its copy plays it. BlackThreadState's own
/// coroutine (ThreadAttackTest) picks when to attack, by its own hero's range and a random roll, and DoAttack turns on
/// the attack child it spawned at Start; a copy's never runs it, so the Black Thread Skull King's and Garmond's Abyss
/// Bullets never showed in the friend's game (probe_bt_attack: the copy threaded with the same attack chosen, its
/// attack routine null, its active attack never set; NOTES 1089). The scene host's attack goes to the copy by name, and
/// faces as the host's did. Unity-free, so it is tested without the game.
/// </summary>
internal static class ThreadAttack {
    /// <summary>The index among the copy's attacks of the scene host's attack, by its name; -1 when the copy has none
    /// of that name.</summary>
    public static int Pick(IReadOnlyList<string> copyAttacks, string hostAttack) {
        for (var i = 0; i < copyAttacks.Count; i++) {
            if (copyAttacks[i] == hostAttack) return i;
        }

        return -1;
    }

    /// <summary>The copy's attack's x scale facing as the scene host's attack did: the copy's size, the host's sign.</summary>
    public static float Facing(float hostX, float copyX) => hostX < 0 ? -System.Math.Abs(copyX) : System.Math.Abs(copyX);

    /// <summary>
    /// The spawner byte that marks a Black Thread attack child's pool spawn in ThrownComponent's updates (FlungThrows'
    /// is 254, no state 255). The attack child's FSM is not the entity's, so each game threw its own spawns at its own
    /// random speed (World A's Song_02 rows: the Abyss Vomit Globs 13.4 units apart after 1 s).
    /// </summary>
    public const byte SpawnMarker = 253;

    /// <summary>
    /// (0.7.2) Whether an enemy throws by attack children of its own, whose spawns follow the scene host's: a Black Thread
    /// enemy, and the Summoned Saviour (Abyss Mass), who has the same attack children without a BlackThreadState. Each
    /// game threw his bullets at its own random angle (7.5 degrees either way) and his globs to its own random side, so a
    /// bullet that burst on a player in one game flew on in the other.
    /// </summary>
    public static bool ThrowsByChildren(bool blackThread, string enemy) =>
        blackThread || enemy is "Abyss Mass" or "Abyss Mass(Clone)";

    /// <summary>Whether a followed spawn's spawner byte is a Black Thread attack child's.</summary>
    public static bool IsThreadSpawn(byte spawnerFsm) => spawnerFsm == SpawnMarker;

    /// <summary>What a game does with a pool spawn of one of the enemy's attack children.</summary>
    public enum SpawnRole {
        /// <summary>Not one of this enemy's attack children's spawns.</summary>
        None,

        /// <summary>The scene host's game: it follows its own.</summary>
        Track,

        /// <summary>Another game: its own goes back to the pool; the scene host's shows instead.</summary>
        PutBack
    }

    /// <summary>The role of a spawn whose attack child is under the enemy's original (underOriginal) or its copy
    /// (underCopy), in a game whose copy the scene host controls (controlled) or not.</summary>
    public static SpawnRole RoleOf(bool underOriginal, bool underCopy, bool controlled) => underOriginal && !controlled ? SpawnRole.Track : underCopy && controlled ? SpawnRole.PutBack : SpawnRole.None;

    /// <summary>Not inlined: a twin skips it, which gives false (each game throws its own, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool FollowsThreadSpawns() => true;

    /// <summary>Not inlined: a twin skips it, which gives false (a copy plays no Black Thread attack, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CopiesThreadAttack() => true;

    /// <summary>How a copy turns visibly threaded on the scene host's word.</summary>
    public enum Shown {
        /// <summary>It already is: nothing.</summary>
        None,

        /// <summary>As the game's own BecomeThreadedRoutine shows it: the start effect, then the black fades in.</summary>
        Fade,

        /// <summary>A late entry's catch-up: long shown in the host's game, so at once, with no start effect.</summary>
        AtOnce
    }

    /// <summary>What the copy does (copyShown: it is visibly threaded already; late: the word came in a late entry's
    /// catch-up).</summary>
    public static Shown ShowOf(bool copyShown, bool late) => copyShown ? Shown.None : late ? Shown.AtOnce : Shown.Fade;

    /// <summary>Not inlined: a twin skips it, which gives false (a copy never visibly threaded, as before: no Black
    /// Thread look, hit shade or death effect in the friend's game).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ShowsThreaded() => true;
}
