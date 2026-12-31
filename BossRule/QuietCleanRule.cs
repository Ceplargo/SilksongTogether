using System;
using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (0.7.4, NOTES 4003) When this game cleans up its memory early. The game does it once its heap is full, wherever the
/// player just is, and stands still for 0.1 s; co-op's network fills it in minutes of one room. So it is done from half
/// full on, at a moment nobody notices (QuietClean).
/// </summary>
internal static class QuietCleanRule {
    /// <summary>The share of the game's own limit from which it is worth it, as the game's IdleMemoryCleaner has it.</summary>
    private const double Share = 0.5;
    private const double GapS = 60;
    /// <summary>The least it has to free, as a share of the limit: the stop is as long however little there is (NOTES 4206).</summary>
    private const double Worth = 0.125;

    /// <summary>Half a screen: an enemy this near a player counts as a fight, asleep or not.</summary>
    private const float NearX = 15f, NearY = 9f;

    /// <param name="leftMb">What the last one left in use: what grew since is all a new one can free.</param>
    public static bool Due(double heapMb, double limitMb, double leftMb, double sinceLastS) =>
        heapMb > limitMb * Share && heapMb - leftMb > limitMb * Worth && sinceLastS >= GapS;

    /// <summary>Whether somebody who would see the stop has an enemy on their screen: this game's own player, and in the
    /// game that runs the room each other player in it, whose enemies would stand still.</summary>
    public static bool Fight(bool runsRoom, (float X, float Y) own, IEnumerable<(float X, float Y)> others,
        IEnumerable<(float X, float Y)> enemies) {
        var players = (runsRoom ? others : Enumerable.Empty<(float X, float Y)>()).Append(own).ToList();
        return enemies.Any(e => players.Any(p => Math.Abs(e.X - p.X) < NearX && Math.Abs(e.Y - p.Y) < NearY));
    }
}
