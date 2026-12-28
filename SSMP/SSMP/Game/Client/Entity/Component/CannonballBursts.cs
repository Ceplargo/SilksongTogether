using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) A followed ball of a Bay Pirate Cannon (FSM Control) bursts where the scene host's does. The ball bounces
/// at its first floor hit and bursts at its second, counted in its own Bounces (2, then 1), an int no update carries. A
/// copy, placed on the host's path, met the floor twice at the first bounce and burst 0.65 s early, or missed that bounce;
/// and its burst's hurt box, on for 0.05 s and set as the last word had it, often never showed (Bay_Ship_06: 10 of the
/// host's 37 and 10 of its 33 samples of that box missing, 2026-12-25_195237 and _200124). Now the host's hits so far ride the byte an update already has for a bomb's bounces, the copy
/// bursts by itself only as the host's falls to its last hit, or by the host's word, and the burst's parts are its own
/// animation's (OwnAhead.IsBlast, ThrownCopies.OwnParts). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class CannonballBursts {
    /// <summary>The ball's FSM, and its int of floor hits left.</summary>
    public const string Fsm = "Control";
    public const string Count = "Bounces";

    /// <summary>Whether a thrown object is such a ball (the Bay Pirate Boss's has another name).</summary>
    public static bool IsBall(string name) => name.StartsWith("Bay Pirate Cannonball", StringComparison.Ordinal);

    /// <summary>The scene host's: the ball's floor hits so far. Read in the air alone: a used ball still holds its last
    /// count until its own start sets it.</summary>
    public static byte Hits(string state, int left, byte before) =>
        state != "Air" || left < 1 ? before : (byte) (left == 1 ? 1 : 0);

    /// <summary>A copy's hits left: the next one bursts it only once the host's, past its bounce, falls again.</summary>
    public static int Left(byte hits, float hostVy) => hits > 0 && hostVy < 0f ? 1 : 2;

    /// <summary>Whether a copy takes a touch this long after its last. The game's Wall R drives the ball into the wall; a
    /// copy, which the follow keeps there, touched it again at each step: 38 bounces rung, each with its shake, in 0.7 s
    /// (2026-12-25_202352-enemies-pair4). A hit left out is the host's word's to bring.</summary>
    public static bool Touches(float since) => since >= 0.25f;

    /// <summary>The fuse of a ball nobody struck, in seconds.</summary>
    public const float LongFuse = 10f;

    /// <summary>
    /// A ball struck back by a needle bursts 0.2 s later (Timer) or on the enemy it meets (Rebounded). A friend's needle
    /// strikes its own copy some 0.05 s before the host's ball, so at 50 ms 2 of 28 copies burst ahead of the host's, up to
    /// 0.12 s and 2.4 units off (2026-12-25_225951-enemies-pair4, probe_ball_friend). A copy lets both go and bursts by the
    /// host's word: 0 of 70. So do its last floor hit (LeavesFloor) and its 2 s of flight (Flight). Not inlined: a probe
    /// skips it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool WaitsForWord() => true;

    /// <summary>
    /// Whether a followed copy lets a floor hit go: the one that would burst it (Left). The game asks three short rays
    /// under the ball for the floor. The host's slid off a corner with none of them on it, and the copy, 0.1 units aside,
    /// burst there: 0.23 s early and a unit up (Bay_Fort_10, 2026-12-26_183100-enemies-pair2, 1 of 15). It bursts by the
    /// host's word, as 12 of those 15 did already.
    /// </summary>
    public static bool LeavesFloor(bool released, int left) => !released && left == 1 && WaitsForWord();

    /// <summary>The state a ball flies in. It bursts there 2 s after it came into it, and each touch brings it in again: a
    /// copy that missed a touch of the host's ran out first (OwnPauses.Timer).</summary>
    public const string Flight = "Air";

    /// <summary>The state each bounce passes, off the floor or a wall, with its sound; the last hit bursts it instead.</summary>
    public const string Rings = "Impact";

    /// <summary>Whether a state's sound is such a ball's bounce. The state first: every sound of that kind asks.</summary>
    public static bool IsBounce(string state, string fsm, string name) =>
        state == Rings && fsm == Fsm && IsBall(name);

    /// <summary>The scene host's byte: its floor hits in the low bit (Hits), its bounces rung in the seven above it.</summary>
    public static byte HitOf(byte sent) => (byte) (sent & 1);
    public static byte WithHit(byte sent, byte hit) => (byte) ((sent & ~1) | hit);
    public static byte WithRing(byte sent) => (byte) (sent + 2);

    /// <summary>How many bounces a copy still has to ring, as BombBounces.Due: none for an older update, come late.</summary>
    public static int Due(byte rung, byte host) {
        var due = ((host >> 1) - (rung >> 1)) & 0x7F;
        return due <= BombBounces.Most ? due : 0;
    }

    /// <summary>
    /// The switch the twin skips: each copy rings its own touches, as before. It touches less often than the host's ball,
    /// or more where the follow holds it on a wall, so the friend heard other bounces (NOTES 3661).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SharesRings() => true;

    /// <summary>The switch the twin skips (a skipped bool method returns false): each copy counts its own hits, as
    /// before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;
}
