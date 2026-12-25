using System;
using System.Runtime.CompilerServices;

namespace SSMP.Animation.Effects.Tools;

/// <summary>
/// (coop, 0.7.2) Unity-free: a player's tools already out as another player comes into their room (a Sting Shard on the
/// ground, a Cogfly). The throw's own message went before that player was there, so the thrower's game tells of each one
/// again: its number, 1 for the newest, and where it is.
/// </summary>
internal static class ToolsOut {
    /// <summary>The length of this info, told apart by it from a throw's (4) and a count's (6).</summary>
    public const int Length = 13;

    /// <summary>The effect info for one: first the throw's own four bytes.</summary>
    public static byte[] Info(bool poisoned, bool right, int number, float x, float y) => [
        (byte) (poisoned ? 1 : 0), 0, (byte) (right ? 1 : 0), 0, (byte) System.Math.Min(number, 255), ..BitConverter.GetBytes(x),
        ..BitConverter.GetBytes(y)
    ];

    /// <summary>Its number and place.</summary>
    public static (int Number, float X, float Y) Read(byte[] info) =>
        (info[4], BitConverter.ToSingle(info, 5), BitConverter.ToSingle(info, 9));

    /// <summary>Whether a game with this many copies of that player's tool out makes one for this number: it is sent more
    /// than once, and to players who were in the room all along.</summary>
    public static bool Missing(int copies, int number) => copies < number;

    /// <summary>The switch thrown_tools+entered's twin skips: none is told of again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Tells() => true;
}
