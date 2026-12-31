using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

internal static class ThrownCopies {
    /// <summary>
    /// (coop, 0.7.1 looks) Whether a thrown copy's parts are its own animation's alone, as the dancers' dives are
    /// (DanceDives.OwnParts): Karmelita's row of 17 bone spears (Spear Slam), which has no FSM. The follow set each
    /// spear's parts as the scene host's last word had them, a moment behind, and its animation set them back: a clatter
    /// at each, 81 tries for the host's 10 as a row came out, and hurt boxes 0.06 s late. (0.7.3) And the Hulk's
    /// jelly bomb's (OwnAhead.IsBlast): burst by its own touch, then by the host's word, its hurt box stayed on longer.
    /// </summary>
    internal static bool OwnParts(string name) => name == "Hunter_Queen_ground_spear_set(Clone)" && PlaysSpears() ||
                                                  CannonballBursts.IsBall(name) && CannonballBursts.Shares() ||
                                                  name.StartsWith("Bay Kelp Jelly Bomb", System.StringComparison.Ordinal) ||
                                                  name.StartsWith(OwnAhead.CaptainsBall, System.StringComparison.Ordinal) ||
                                                  FollowedCorpses.IsPiece(name);

    /// <summary>(0.7.3) Whether that part of a thrown copy, and what is under it, is its own animation's: a Blue Whale's
    /// boulder's splash, set off once as it lands. Its rock's picture and hurt box stay the host's word's. (0.7.4) And a
    /// coal spear's blast, whose hurt box is on for 0.06 s: a word a moment old, or a lost one, kept it off (NOTES 4089).
    /// And all that a First Sinner's bomb blast holds; when it goes off, after a random wait, stays the host's word's (NOTES 4147).
    /// An Abyss Bullet's burst alike (NOTES 4151).</summary>
    internal static bool OwnPart(string name, string part) =>
        part == "Splash Effects" && name.StartsWith("Bone_Boulder BlueWhale(", System.StringComparison.Ordinal) ||
        part == "Lava_Rock_Explode0001" && name.StartsWith("Dock Coal Spear", System.StringComparison.Ordinal) ||
        part != "Blast" && IsBombBlast(name) ||
        part is "hero_damager" or "haze2" or "blast" or "ring" or "particles" && IsAbyssBullet(name);

    /// <summary>(0.7.4) Whether the colliders and renderers on such a part are its own animation's too: a First Sinner's
    /// blast's and an Abyss Bullet's burst's, so they hurt as this game's own picture shows them (NOTES 4147, 4151). The
    /// others' stay the host's word's.</summary>
    internal static bool OwnBoxes(string name) => IsBombBlast(name) || IsAbyssBullet(name);

    private static bool IsBombBlast(string name) => name.StartsWith("First Weaver Bomb Blast", System.StringComparison.Ordinal);

    private static bool IsAbyssBullet(string name) => name.StartsWith("Abyss Bullet", System.StringComparison.Ordinal);

    /// <summary>(0.7.1 looks) Not inlined: a twin skips it, which gives false (the parts follow the word, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool PlaysSpears() => true;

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
    /// (coop, 0.7.1 hits) What a spawn action whose replay was left out stores: nothing, as nothing was spawned. Its
    /// state's next replayed steps (a place, a speed) are for that throw, and moved the one spawned before it: Lost
    /// Lace's tendril made out past her arena, where it ends at once, was put at the next one's place inside and stayed
    /// out there as a second one (NOTES 2831).
    /// </summary>
    internal static T? StoredAfterSkip<T>(T? stored) where T : class => ForgetsSkipped() ? null : stored;

    /// <summary>(0.7.1 hits) Not inlined: the stored-object twin skips it, which gives false (the spawn before's kept).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool ForgetsSkipped() => true;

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

    /// <summary>(0.7.1 hits) Not inlined: the late-copy memory's twin skips it, which gives false (a replay is left out
    /// only while the late copy is still followed, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool RemembersLateCopies() => true;
}

/// <summary>
/// (coop, 0.7.1 hits) The throws this game made itself from the scene host's update (ThrownComponent.CopiesLate), by the
/// scene host's number: their replayed spawn may still come, after the copy ended. Lost Lace's ground tendrils that go
/// after 0.1 s were made again by the resend 0.19 s later, one out 2.4 s with its hurt box (NOTES 2828).
/// </summary>
internal sealed class LateCopies {
    /// <summary>
    /// Seconds a resent spawn can come after the update it was first sent with: two losses in a row (or one on each way,
    /// to the server and on), each known after at most RttTracker.MaxRttThreshold (1 s) and sent again with the next
    /// update, at most CongestionManager.LowSendRate (0.05 s) later.
    /// shortcut: a third loss in a row at a round trip of 0.5 s or more comes later and shows twice; raise it if seen.
    /// </summary>
    internal const float RemembersS = 2.1f;

    private readonly Dictionary<byte, float> _made = new();

    internal void Made(byte number, float now) => _made[number] = now;

    /// <summary>Whether that number's replayed spawn is of a throw already copied here; asked once per copy, so the
    /// number's next throw is made (they come round after 199, and start over at a host change: Clear).</summary>
    internal bool Takes(byte number, float now) =>
        _made.Remove(number, out var at) && now - at <= RemembersS && ThrownCopies.RemembersLateCopies();

    internal void Clear() => _made.Clear();
}
