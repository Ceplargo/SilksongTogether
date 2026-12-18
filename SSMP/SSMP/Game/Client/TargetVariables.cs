using System;
using System.Collections.Generic;

namespace SSMP.Game.Client;

/// <summary>
/// (coop) The FSM variable names an enemy's target-consuming actions hold a player in, for the enemy retarget
/// (GamePatcher.EnemyTargeting): which may be rewritten to the approved player, and which, left empty, still stand for
/// the hero.
/// </summary>
internal static class TargetVariables {
    /// <summary>Variables that hold the enemy's target: safe to rewrite to the approved player.</summary>
    private static readonly HashSet<string> Targets = new(StringComparer.OrdinalIgnoreCase) {
        "Hero", "Target", "Target Object", "TargetObject", "Player"
    };

    /// <summary>A variable that holds the enemy's target.</summary>
    public static bool IsTarget(string variableName) => Targets.Contains(variableName);

    /// <summary>
    /// (0.7 hits, NOTES 2650) Whether an empty target field still stands for the hero. Not for one bound to another named
    /// variable: the game's 1.1 build leaves Moorwing's "Escape Point" empty, and the retarget made her escape a chase of
    /// a player that never roars, where in the game alone her In Air 2 chase finds nothing and she roars on. In the new
    /// game's dumps (all 547 rooms) the one other variable on a retargeted field that holds the hero is "Current Target"
    /// (1,844 of its 1,864 set values), so it keeps its empty-is-the-hero rule, as do an unbound field and the target
    /// names.
    /// </summary>
    public static bool EmptyMeansHero(string? variableName) =>
        !KeepsBoundEmpty() || string.IsNullOrEmpty(variableName) || IsTarget(variableName!) ||
        variableName!.Equals("Current Target", StringComparison.OrdinalIgnoreCase);

    /// <summary>Not inlined: moorwing_escape's twin skips it, which gives false (every empty field is the hero again, as
    /// before).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool KeepsBoundEmpty() => true;

    /// <summary>
    /// (0.7 sounds A, NOTES 2443) The two other tests a Citadel Bat's Control makes of its target, beside the retargeted
    /// GetDistance. Left on this game's own hero, they went round in one frame: a friend within 5 units of the bat turned
    /// it (Flapping), and this game's hero over 7 away on the side it faces sent it through Turn, Chase and Set Flap Time
    /// back to Flapping. After 1,000 rounds PlayMaker switches the FSM off: the bat hung there and never attacked again,
    /// 2,000 voice plays went out, and the game stood still for 0.3 s. Other enemies mix the same tests (Lace, the
    /// Phantom, pilgrims); none of them went round in the recorded runs, so they keep this game's own hero here.
    /// </summary>
    public static readonly string[] BatChecks = ["GetXDistance", "CheckFacingTarget"];

    /// <summary>Whether a BatChecks action aims at the bat's approved player, as its GetDistance does.</summary>
    public static bool AimsBatCheck(string action, string? fsm, string owner) =>
        AimsBats() && fsm == "Control" && owner.StartsWith("Citadel Bat", StringComparison.Ordinal) &&
        Array.IndexOf(BatChecks, action) >= 0;

    /// <summary>Not inlined: bat_target's twin skips it, which gives false (both tests read this game's own hero).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool AimsBats() => true;

    private static int _room;
    private static readonly HashSet<(int, object, object)> Told = new();

    /// <summary>
    /// (0.7 hits, NOTES 2651) The info line for an action's field left empty, built only the first time in this room;
    /// null after. Each run names the enemies the rule touched (a takeover's new leader has the scene's empty value
    /// where the old one had it filled). The retarget can pass the same field every frame, so a later pass allocates
    /// nothing: the key is the enemy's own scene and the action and field objects, and the line is built from a static
    /// builder only when told. Cleared when the active scene changes, not the enemy's own: a boss scene loaded beside
    /// the room's own would otherwise clear it on every pass of two enemies.
    /// </summary>
    public static string? LineOnce<TState>(int activeRoom, int ownScene, object action, object field, TState state,
        Func<TState, string> build) {
        if (activeRoom != _room) {
            _room = activeRoom;
            Told.Clear();
        }

        return Told.Add((ownScene, action, field)) ? build(state) : null;
    }
}
