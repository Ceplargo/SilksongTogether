using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) An arena wave's enemies give nothing where the game says so: as a wave starts, its BattleWave
/// (clearDeathDrops) empties their small, medium and large rosaries, their shell shards and their item drops, quest items
/// aside. A copy sits at the room's root, outside its wave, so it kept them all and paid the friend for each kill: the
/// Bay_01 assault, 6 of 6 kills, 7 coins each, the host none (NOTES 3742). A copy is emptied once its original in this
/// game is: a follower's own waves start with the scene host's (BossRule's ArenaWaves), a late one's too. One killed
/// before its wave starts pays both, as in the game alone: Under_07's first Heavy works in plain view (NOTES 3748).
/// Unity-free, so it is tested without the game.
/// </summary>
internal static class WaveDrops {
    /// <summary>Whether a copy's drops are emptied now, by HealthManager.HasClearedItemDrops, which only a wave's start
    /// sets, of its original and of itself. Not inlined: the twin skips it, which gives false (a copy pays, as before
    /// 0.7.3).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Empties(bool originalCleared, bool copyCleared) => originalCleared && !copyCleared;
}
