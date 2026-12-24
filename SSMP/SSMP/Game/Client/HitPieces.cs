using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7.1 hits, NOTES 2993) The loose metal a hit knocks off a Cogwork Dancer, and a dead one's chunks, fly and
/// clink alike in every game: each game threw its own at random. No message is sent: a throw takes its random numbers
/// from what every game knows of it already, the dancer's health before the hit (it comes with each change of health),
/// and each piece's bounces from its throw and its own count. The pieces still fall by each game's own physics, from
/// where that game has the dancer. Unity-free, so SSMP.Tests tests it; the hooks are GamePatcher's.
/// </summary>
internal static class HitPieces {
    private sealed class Piece {
        public int Seed;
        public int Bounces;
    }

    private static readonly ConditionalWeakTable<object, Piece> Pieces = new();

    /// <summary>The switch the twin skips: each game throws its own, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Alike() => true;

    /// <summary>The health the dancer had before another player's hit being played here now, else null (a hit of this
    /// game's own: its health as it is).</summary>
    public static int? Before;

    public static bool InRoom(string room) => room == "Cog_Dancers";

    /// <summary>Whether a thrower's pieces go by the hit: the Cogwork Dancers' and their chunks', in their room.</summary>
    public static bool Throws(string room, string thrower) =>
        InRoom(room) && (thrower.StartsWith("Dancer A") || thrower.StartsWith("Dancer B") ||
                                  thrower.StartsWith("Death Chunks"));

    /// <summary>A throw's number, the same in every game (a copy's name ends in "(Clone)").</summary>
    public static int Seed(string thrower, int number) {
        var name = thrower.Replace("(Clone)", "").TrimEnd();
        return Mix(number * 31 + (name.Length > 0 ? name[name.Length - 1] : 0), name.Length);
    }

    /// <summary>A piece was thrown, the index-th of its throw; one from a pool again starts anew.</summary>
    public static void Thrown(object piece, int seed, int index) {
        var known = Pieces.GetOrCreateValue(piece);
        known.Seed = Mix(seed, index);
        known.Bounces = 0;
    }

    /// <summary>The word a dancer's slam sends (Stomp Slash 1), on which each chunk lying there jumps.</summary>
    public const string Slam = "ARENA IMPACT";

    /// <summary>Whether a register event goes on to the other games: the Cogwork Dancers' slam. Another room's (the Clover
    /// Dancers' Clover_10) stays as it was.</summary>
    public static bool PassesSlam(string room, string? word) => word == Slam && InRoom(room) && Alike();

    /// <summary>The number for this piece's next bounce, or null for one no such throw made.</summary>
    public static int? Bounce(object piece) =>
        Pieces.TryGetValue(piece, out var known) ? Mix(known.Seed, ++known.Bounces) : null;

    private static int Mix(int a, int b) => unchecked((a * 486187739 + b + 1) * 16777619);
}
