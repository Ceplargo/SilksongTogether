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

    /// <summary>The value to give: the host's, plus the update's age for a row's timer.</summary>
    public static float Given(string name, string fsm, string variable, float value, float age) {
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

    /// <summary>The switch a twin skips: the host's value is given as sent.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Advances() => true;
}
