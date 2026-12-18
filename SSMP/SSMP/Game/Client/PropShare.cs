using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client;

/// <summary>
/// (coop, 0.7 hits) A room's props (a Breakable, a hanging HitRigidbody2D) take the hits the scene host's boss and its
/// throws gave them, in every game. Each game's copy of a boss or a throw runs about 0.05 s behind its original (the
/// online delay), so on a fast dive or charge its damage box swept props the original just missed, or missed what it
/// hit: Moorwing's slash broke a pole and her sickle cracked a sign in one game only (Greymoor_05, NOTES 1532), the
/// Skull King's charge broke a moss ball 3.3 s early in the other game (Bonetown, Looks' run 2026-12-07_202631). Now a
/// copy's damage passes props by, and the scene host's game sends each prop hit of its originals (PropHits), which the
/// other games give the same prop. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class PropShare {
    /// <summary>A sent prop is this far (units) from its place in the scene host's game at most: a swinging prop
    /// moves on its own physics in each game.</summary>
    public const float Reach = 2f;

    /// <summary>Other games: whether a copy's hit on a prop is passed by.</summary>
    public static bool CopyPasses(bool copy, bool prop) => copy && prop && Shares();

    /// <summary>The scene host: whether its original's hit on a prop goes to the other games: the prop took it.</summary>
    public static bool Sends(bool original, bool prop, bool responded) => original && prop && responded && Shares();

    /// <summary>
    /// The prop a sent hit names: of the props found here (name, place), the one of its name nearest its place in the
    /// scene host's game, within <see cref="Reach"/>; -1 when none.
    /// </summary>
    public static int Pick(IReadOnlyList<(string Name, float X, float Y)> found, string name, float x, float y) {
        var best = -1;
        var bestSq = Reach * Reach;
        for (var i = 0; i < found.Count; i++) {
            if (found[i].Name != name) continue;
            var dx = found[i].X - x;
            var dy = found[i].Y - y;
            var sq = dx * dx + dy * dy;
            if (sq > bestSq) continue;
            bestSq = sq;
            best = i;
        }

        return best;
    }

    /// <summary>(coop, 0.7 looks, fix 4(b)) The scene host: whether a room FSM's collision event (Collision2dEvent,
    /// Collision2dEventLayer: Greymoor_05's greymoor_breakable_plat, Greymoor_08's chain platform, a Wall Breaker body
    /// on their colliders) goes to the other games: it moved the FSM (left), and the body was an original's of this
    /// game (Moorwing's sickle broke the platform in the host's game only, 015624: no hit, so no prop hit), and the
    /// listener's tag is Wall Breaker: the hooks fire for every listener, and enemies' and bosses' own FSMs, which SSMP
    /// drives in the other games from the host's state, listen with other tags (3927 in the rooms' dumps).</summary>
    public static bool SendsCollision(bool left, bool original, string? tag) =>
        left && original && tag == WallBreaker && CollisionBreaks();

    /// <summary>The tag of the room objects a breaking body breaks (the 7 breakable platforms' listeners).</summary>
    public const string WallBreaker = "Wall Breaker";

    /// <summary>Other games: whether a sent collision break is given: this game's FSM is still in the state the scene
    /// host's left, so a break its own game already made isn't played twice.</summary>
    public static bool TakesCollision(string active, string left) => active == left && CollisionBreaks();

    /// <summary>The switch collision_break's twin skips: each game's room FSMs take only their own collisions.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CollisionBreaks() => true;

    /// <summary>The switch prop_hits' twin skips: each game's copies hit props by their own boxes again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>(coop, 0.7 hits, NOTES 2650) A sent prop hit's source here: the copy of the damager that struck it, else
    /// the prop itself, as RosaryHits strikes a cache from its own place. A Breakable's Hit reads the source unguarded
    /// (its hit effect's place, a spike's DamageEnemies), so a hit with none, its enemy's copy not here, threw inside the
    /// reliable entity update. Not MissedHitSource's stand-in: that one counts as another player's, and a sent prop hit
    /// is an enemy's.</summary>
    public static T SourceOf<T>(T? copy, T prop) where T : class => copy ?? prop;
}
