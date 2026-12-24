using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed copy's FSM timer, given from the scene host's update, runs on from where the host's
/// stands now, not from where it stood when sent: the update's age is added. The Bell Beast's AtkBells (FSM Control):
/// In Air adds to End Timer each second and sends END to Dormant at 2, 30 to 90 ms before the next landing. The copy's
/// timer, given the host's value from an update a transit old, ended a transit later, and the copy landed once more and
/// rang an impact the host's game never played (6 of 24 Bursts, host first, lag 50; 2026-12-09_052344, _052612,
/// _052844). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class GivenTimers {
    /// <summary>Object name prefix, FSM, the float that counts up one a second.</summary>
    private static readonly (string Prefix, string Fsm, string Float)[] Rows = [
        ("BoneBeast AtkBell", "Control", "End Timer")
    ];

    /// <summary>
    /// (coop, 0.7.1 looks) The bombs whose FSM Control arms them once Timer is under 0 AND they are inside a fixed box
    /// (Explode X/Y Min/Max): Trobbio's two. The friend's copy,
    /// a hair inside the box as the host's had just left it, armed and blew 0.48 s before the host's, which had to come
    /// back in first (2026-12-20_020503-sweep-pair2; 1 bomb in 375). Not the third with such a box, the Bell Eater's
    /// (Giant Centipede Bomb): it warns in a one-frame state (Time Up, back to Air) that no update names, so a copy that
    /// waits for the host's word never warns (2026-12-20_041330 and _041623-sweep-pair2, 6 of 6 warnings missing).
    /// </summary>
    private static readonly string[] BoxBombs = ["Trobbio Bomb", "Trobbio Cross Bomb"];

    /// <summary>Whether the object is one of BoxBombs.</summary>
    public static bool IsBoxBomb(string name) => Array.Exists(BoxBombs, b => name.StartsWith(b, StringComparison.Ordinal));

    /// <summary>The least time left a box bomb's copy is given, in s. The host's update comes 15 times a second, so the
    /// copy's own timer never runs out while they do, and it arms by the host's state; once they stop (the host left, or
    /// its bomb is gone) the copy arms by itself this long after, as the game alone would. 0.5 ran out in one hung frame:
    /// it counts as up to 0.33 s, twice for a bomb that bounces or kicks in it (2026-12-20_042010-pair2).</summary>
    public const float ArmsAfter = 1f;

    /// <summary>The value to give: the host's, plus the update's age for a row's timer.</summary>
    public static float Given(string name, string fsm, string variable, float value, float age) {
        if (value < ArmsAfter && variable == "Timer" && fsm == "Control" &&
            IsBoxBomb(name) && ArmsWithHost()) {
            return ArmsAfter;
        }

        if (age <= 0f) return value;
        foreach (var row in Rows) {
            if (variable == row.Float && fsm == row.Fsm && name.StartsWith(row.Prefix, StringComparison.Ordinal) &&
                Advances()) {
                return value + age;
            }
        }

        return value;
    }

    /// <summary>
    /// (0.7 sounds B, NOTES 2381) The byte a scene host's thrown update carries: its own half round trip in ms, clamped
    /// to a byte. The hosting game's round trip is to its own server on the PC (about 14 ms), so with the friend leading
    /// a room its copies' age left out the friend's leg (measure/sb-bellprint, 2026-12-11_082022: age 0.007 against about
    /// 0.078; the AtkBell's END a transit late, after its own next landing: one more bounce, four rings).
    /// </summary>
    public static byte SentLeg(float roundTripMs) =>
        float.IsNaN(roundTripMs) || roundTripMs <= 0f ? (byte) 0 : (byte) System.Math.Min(255, (int) (roundTripMs / 2f + 0.5f));

    /// <summary>An update's age past its arrival: this game's half round trip and the scene host's leg it carried.</summary>
    public static float Age(float roundTripMs, byte senderLegMs) =>
        roundTripMs / 2000f + (CountsLeader() ? senderLegMs / 1000f : 0f);

    /// <summary>The switch given_timers' friend-leading twin skips: the scene host's leg is left out again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CountsLeader() => true;

    /// <summary>(coop, 0.7.1 looks) The switch bomb_arming's twin skips: a box bomb's copy arms by its own timer again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ArmsWithHost() => true;

    /// <summary>The switch a twin skips: the host's value is given as sent.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Advances() => true;
}
