using System.Globalization;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.1 hits, NOTES 2608) The room message that tells where a player taunted, and the Cogworker's own range test.
/// Hornet's FSM sends DID TAUNT (EventRegister) in the taunting player's game only; a Cogworker's detect_taunt FSM hears
/// it in its Idle state, measures its owner's distance to the hero (GetDistanceV2, Vector3.Distance) and, when Range (12)
/// is that or more (FloatCompare: equal or greater), sends its owner TAUNT RECEIVED (Working, Work End, Chase Target to
/// Alerted). Unity-free, so BossRule.Tests compiles it.
/// </summary>
internal static class TauntHearing {
    public const string Prefix = "Taunt Heard:";
    public const string Event = "DID TAUNT";
    public const string Listener = "detect_taunt";
    public const string Idle = "Idle";
    public const string Received = "TAUNT RECEIVED";

    /// <summary>The message: where the taunting hero stood.</summary>
    public static string Format(float x, float y, float z) =>
        Prefix + string.Join("|", new[] { x, y, z }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));

    /// <summary>A message's body (after the prefix) read back, or null when it is not one.</summary>
    public static (float X, float Y, float Z)? Parse(string body) {
        var parts = body.Split('|');
        if (parts.Length != 3) return null;
        var v = new float[3];
        for (var i = 0; i < 3; i++) {
            if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) return null;
        }

        return (v[0], v[1], v[2]);
    }

    /// <summary>detect_taunt's Check: TAUNT RECEIVED when Range is the distance or more.</summary>
    public static bool Hears(float range, float distance) => range >= distance;
}
