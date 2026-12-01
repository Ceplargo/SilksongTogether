using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// (coop, 0.5 enemies A) Whether the scene host sends an entity's hurt boxes' state (its DamageHero component) ahead of
/// a replayed turn. A hurt box the entity's DamageHero component owns is switched by that component's data, read in
/// SSMP's update; a replayed SetRotation (OwnTurn) goes out at once, in the FSM's update. The Swamp Mosquito's Stab 1
/// switches its Stab Collider on until the state ends, and Stab 2 turns it back to 0: in the friend's game the turn came
/// a packet before the box went off, a 3.0 by 0.7 box at 0 degrees for a frame or two (6 of 9 stab ends, Shadow_19, runs
/// 2026-11-30_1016 to _1018; the call log of run 2026-11-30_104228; NOTES 729). Now a replayed turn takes the boxes'
/// state of the same step with it, ahead of it. Unity-free, so it is tested without the game.
/// </summary>
internal static class TurnBoxes {
    /// <summary>Whether the boxes' state goes out ahead of this replayed action: a turn, of an entity with a DamageHero
    /// component.</summary>
    public static bool SendsFirst(bool turn, bool hasBoxes) => turn && hasBoxes && SendsBoxesFirst();

    /// <summary>Not inlined: its check's twin skips it, which gives false (the boxes left to SSMP's update, as before).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsBoxesFirst() => true;
}
