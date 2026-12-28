using System;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.3) The seeds of the Blue Whale's bullets and her vines' pustules: particles that hurt, which each game drew by
/// a seed of its own, so no bullet of one screen was on the other's (NOTES 3723). Unity-free, so it is tested without the
/// game.
/// </summary>
internal static class BulletSeeds {
    /// <summary>Her body's, fired by an action the scene host's game sends: it draws the seed and sends it along.</summary>
    public const string Body = "Pt Damaging Orbs";

    /// <summary>A pustule's, which each game's own state machine fires: its seed is made from its place.</summary>
    private const string Pustule = "Pt Projectiles";

    /// <summary>The seed for a volley of that object, never 0; 0 for an object that is neither.</summary>
    public static int Of(string name, float x, float y, Func<int> draw) => name switch {
        Body => draw() | 1,
        // to 2 units: the same vine is placed by the scene host, so both games read one place but for the last digits
        Pustule => ((int) System.Math.Round(x / 2) * 7919 + (int) System.Math.Round(y / 2) * 104729) | 1,
        _ => 0
    };

    /// <summary>The seed of that object's nth particle system.</summary>
    public static uint Nth(int seed, int n) => unchecked((uint) seed * 2654435761u + (uint) n * 40503u);

    /// <summary>Not inlined: whale_bullets' twin skips it, which gives false (each game draws its own).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool Alike() => true;
}
