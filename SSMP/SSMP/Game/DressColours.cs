using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game;

/// <summary>
/// (coop, 0.7.3) Each player's dress in their own colour: the host's is the game's own red, a friend gets the first of
/// blue, green and yellow nobody in the game wears, and one who comes back in the same session their old one if it is free.
/// </summary>
internal static class DressColours {
    public const byte Red = 0, Blue = 1, Green = 2, Yellow = 3;

    /// <summary>The colour of a player who joins, noted in <paramref name="had"/>; <paramref name="worn"/>: the colours
    /// of all in the game. A fifth player finds none free and is red. Not inlined: a check's twin skips it, and then all
    /// are red.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static byte Pick(string player, bool host, IDictionary<string, byte> had, ICollection<byte> worn) {
        if (host) return Red;
        if (had.TryGetValue(player, out var own) && !worn.Contains(own)) return own;
        for (var colour = Blue; colour <= Yellow; colour++) {
            if (!worn.Contains(colour)) return had[player] = colour;
        }

        return Red;
    }

    /// <summary>How far the game's own hue shift turns the dress's red, as a part of the colour wheel.</summary>
    public static float Hue(byte colour) => colour switch {
        Blue => 0.65f,
        Green => 0.36f,
        Yellow => 0.185f,
        _ => 0f
    };

    /// <summary>How much brighter than the picture it is drawn: a yellow as dark as the red reads as brown.</summary>
    public static float Gain(byte colour) => colour == Yellow ? 1.6f : 1f;
}
