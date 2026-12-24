using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Action;

/// <summary>
/// (0.7.1 hits, K3) What the scene host sends of a SpawnObjectFromGlobalPoolOverTime: each object as it drops it, and the
/// copy drops one for each. Before, it sent the state's start and the copy dropped one every period for as long as it saw
/// the state: Lost Lace's dash of 0.2 s drops a tendril every 0.1 s, so whether the second came was decided by each game's
/// own frames, and the friend missed it in 8 of 52 dashes (NOTES 2820). Today it shows on Lost Lace alone: Trobbio's and
/// the Last Judge's are followed as throws (FlungThrows), the Thread Sphere Slashes at a caught hero are that player's
/// game's (CatchSphere). Unity-free, so it is tested without the game.
/// </summary>
internal static class OverTimeSpawns {
    /// <summary>Whether the action is sent now: at a drop, not at the state's start.</summary>
    public static bool Sends(bool atDrop) => atDrop == SendsEach();

    /// <summary>Not inlined: the boss sweep's twin skips it in both games, which gives false (as before 0.7.1).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsEach() => true;

    /// <summary>Where the copy drops it: where the scene host's was dropped (hosts), not where the copy's spawn point is
    /// now (own). The copy trails a dash, so Lost Lace's tendrils hurt 1 to 4 units to the side of hers. Without
    /// SendsEach the host's place is the state's start, so the copy's own stands.</summary>
    public static (float X, float Y) Place((float X, float Y) hosts, (float X, float Y) own) =>
        SendsEach() && AtHostsPlace() ? hosts : own;

    /// <summary>Not inlined: the boss sweep's second twin skips it, which gives false (the copy's own place).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool AtHostsPlace() => true;
}
