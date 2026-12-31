using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (coop, 0.7.4) What a copy's states still have running (EntityFsmActions.ActionInState) as the copy is switched off. It
/// ended at a state change or with the copy's object only: at a takeover the copy goes off, changes no state and stays,
/// so a charging Bone Goomba Large's shakes went on beside the original's own until the room changed (left_rumble).
/// Unity-free, so SSMP.Tests compiles it.
/// </summary>
internal static class CopyOff {
    /// <summary>Whether a running action of a copy going off ends, as leaving its state ends it.</summary>
    /// <param name="takenOver">This game takes the enemy over: the original's own state goes on.</param>
    /// <param name="restarts">Its FSM's RestartOnEnable. The game leaves the state of an object that goes off only with
    /// it (Fsm.Stop); without, the state goes on once the object is back.</param>
    /// <param name="delayed">A replay of delayed spawns or a delayed one-shot: it runs out its waits, as the scene
    /// host's game may have made them all (DelaySpawns).</param>
    internal static bool Ends(bool takenOver, bool restarts, bool delayed) =>
        !delayed && (takenOver || restarts) && EndsActions();

    /// <summary>Not inlined: left_rumble's twin skips it, which gives false: they go on, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool EndsActions() => true;
}
