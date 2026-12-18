using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

internal static class ThrownCopies {
    /// <summary>
    /// Whether a throw the scene host's update lists gets a copy here: none yet, on the room's first update or any
    /// later one (a throw its dying parent took away, RestoresMissingThrows), but not one whose copy ended itself here
    /// (it broke on the friend, or landed first: made again, it showed and flew on, the whole-branch review of
    /// 2026-11-05).
    /// </summary>
    internal static bool NeedsCopy(bool first, bool hasCopy, bool endedItself) =>
        !hasCopy && !(endedItself && LeavesEndedCopies()) && (first || RestoresMissingThrows());

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool LeavesEndedCopies() => true;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool RestoresMissingThrows() => true;

    internal static bool StopsAtNativeEnd(bool recovered) => recovered && EndsRecoveredThrows();

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool EndsRecoveredThrows() => true;

    /// <summary>(0.3.21) Whether a thrown copy's Animator always animates while a copy (<see cref="CopyCulling{TAnimator,TMode}"/>):
    /// one culled whose clips key no animation events (an event would play off screen where the game alone culls it).</summary>
    internal static bool Animates(bool culled, bool hasEvents) => culled && !hasEvents && AnimatesCopies();

    /// <summary>(0.3.21) Not inlined: blast_follow's twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool AnimatesCopies() => true;

    /// <summary>(0.4 enemies Task 5) Whether a boss's own object is out of sight here while SSMP's copy of the boss plays
    /// the clip of the state that puts it away (the Last Judge's Catch): the clip comes ahead of the scene host's update
    /// that ends the object, and the friend's censer showed two reads past her catch (censer_place).</summary>
    internal static bool EndsOnCatch(string? playing, string catchClip) => playing == catchClip && EndsOnOwnCatch();

    /// <summary>(0.4 enemies Task 5) Not inlined: censer_catch's twin skips it, which gives false.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool EndsOnOwnCatch() => true;

    /// <summary>
    /// (coop, 0.6 enemies B) Whether a copy's replayed spawn of a followed throw is left out: the scene host's thrown
    /// update reached this game first (0.2 s before the replay in the recorded rows; a lost update whose resend came
    /// without its thrown objects, ResendRules.DropsOldThrows, does that), so this game already made its own copy of
    /// the throw from it (CopiesLate, RestoresMissingThrows), and the replay made a second that flew on unfollowed:
    /// the Roachkeeper Chef's Maggot Blobs 8 for 4, Trobbio's bombs 6 for 3 in the friend's game (NOTES 1093).
    /// </summary>
    internal static bool SkipsReplay(bool copiedFirst) => copiedFirst && SkipsCopiedReplays();

    /// <summary>(0.6 enemies B) Not inlined: thrown_first's twin skips it, which gives false (both made, as before).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool SkipsCopiedReplays() => true;

    /// <summary>
    /// (0.7 looks) The turn a late copy (ThrownComponent.CopiesLate) takes about x and y: the scene host's, which its
    /// first update carries (FollowsTurn then keeps them and follows z). The Last Judge's Flame Wave spawns turned 180
    /// about y on one side (its root (0, 180, 180) in her game); a late copy came from the pool at (0, 0, 180), faced the
    /// other way, and its boxes lay mirrored round it (Dmg 1 1.7 behind its body, not 1.7 ahead: 3.4 units from the
    /// host's; NOTES 2706).
    /// </summary>
    internal static (float X, float Y) LateTurn(float hostX, float hostY, float ownX, float ownY) =>
        TakesHostTurn() ? (hostX, hostY) : (ownX, ownY);

    /// <summary>(0.7 looks) Not inlined: the late-copy turn's twin skips it, which gives false (the pool's turn).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool TakesHostTurn() => true;
}
