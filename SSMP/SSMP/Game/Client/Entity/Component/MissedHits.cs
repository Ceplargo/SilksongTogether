using System;
using System.Collections.Generic;
using System.Linq;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) In the scene host's game, which of another player's landed hits on an enemy its copied swing missed there.
/// Each landed hit (that game's health change down) is answered by one copied-swing hit on the enemy here within Window
/// either side; one with no answer once Window has passed is due, so the scene host's game plays it (its hit and its
/// stun, as a copied swing's hit). In the new 0.3.14 gate Mossbone Mother's copy trailed her Swoop 2 to 4 units: the
/// friend's swing landed on the copy and its copied swing passed over her, so her stun came 3 hits late. Unity-free, so
/// it is tested without the game.
/// </summary>
internal sealed class MissedHits {
    /// <summary>How far apart (s) a landed hit and a copied-swing hit may come and still be one hit.</summary>
    public const double Window = 0.5;

    private static readonly Dictionary<int, MissedHits> ByEnemy = new();

    private readonly List<(double At, float Stun, int Kind, int Before)> _landed = [];
    private readonly List<double> _shown = [];

    /// <summary>That enemy's record (by its health manager's instance id) in this room.</summary>
    public static MissedHits For(int enemy) {
        if (!ByEnemy.TryGetValue(enemy, out var hits)) {
            hits = new MissedHits();
            ByEnemy[enemy] = hits;
        }

        return hits;
    }

    /// <summary>A new room: no record kept.</summary>
    public static void Clear() => ByEnemy.Clear();

    /// <summary>Another player's game reported its hit on the enemy at that time, with the stun it had there and the
    /// enemy's health before it (HitPieces).</summary>
    public void Landed(double at, float stun = 1f, int kind = 0, int before = 0) {
        if (!Answer(_shown, at)) _landed.Add((at, stun, kind, before));
    }

    /// <summary>A copied swing hit the enemy here at that time.</summary>
    public void Shown(double at) {
        var i = _landed.FindIndex(l => System.Math.Abs(l.At - at) <= Window);
        if (i >= 0) {
            _landed.RemoveAt(i);
        } else {
            _shown.Add(at);
        }
    }

    /// <summary>
    /// The stuns of the landed hits no copied swing answered within Window, now past it; each is due once. With atOnce
    /// (copied swings no longer damage the enemy: GamePatcher.OnlyLandedHits) every landed hit is due at once.
    /// </summary>
    public List<float> Due(double now, bool atOnce = false) => DueHits(now, atOnce).Select(h => h.Stun).ToList();

    /// <summary>As Due, each with its hit's kind (HitKind). With no hit waiting (most frames) the shared empty list, which
    /// callers only read: each entity asks every frame (SkipsEmptyDues).</summary>
    public List<(float Stun, int Kind, int Before)> DueHits(double now, bool atOnce = false) =>
        _landed.Count == 0 && _shown.Count == 0 && SkipsEmptyDues() ? NoHits : TakeDue(now, atOnce);

    // shared by every enemy: callers must not change it
    private static readonly List<(float Stun, int Kind, int Before)> NoHits = [];

    /// <summary>(coop) Whether DueHits skips its work with no hit waiting (optimization: allocation by part, test PC job
    /// 25). Not inlined: the twin skips it, and each entity's ask builds its list and closures every frame again.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static bool SkipsEmptyDues() => true;

    // its own method: the closures over now and atOnce are made where the method starts, so DueHits' check comes first
    private List<(float Stun, int Kind, int Before)> TakeDue(double now, bool atOnce) {
        _shown.RemoveAll(t => now - t > Window);
        var due = _landed.Where(l => atOnce || now - l.At > Window).Select(l => (l.Stun, l.Kind, l.Before)).ToList();
        _landed.RemoveAll(l => atOnce || now - l.At > Window);
        return due;
    }

    /// <summary>
    /// (coop, 0.7.4) Whether a landed hit still plays on an enemy with that health: one alive, or one the game leaves
    /// standing at 0 for its own script to end (its special death). There the player's own hits go on moving that script:
    /// the hit after the one that empties Grand Mother Silk starts her next phase.
    /// </summary>
    public static bool Plays(int hp, bool specialDeath, bool dead) => hp > 0 || specialDeath && !dead;

    /// <summary>
    /// (coop, 0.7.4) An enemy's health after a landed hit played on it for 1: what it had, and what its script added on
    /// that hit (Grand Mother Silk's next phase). The game leaves a not lethal hit's enemy at 1 or more, so a 1 is no rise.
    /// shortcut: an addition no larger than the debt below 0 is not seen, worth telling apart once a script adds that little.
    /// </summary>
    public static int Left(int before, int after) => after > System.Math.Max(before, 1) ? after + 1 : before;

    /// <summary>
    /// (coop, 0.7.4) Whether another player's landed hit asks for the enemy's death here: the hit that empties it, and one
    /// at 0 while its script still waits for its death. The game asks on every hit of the player's own at 0; a script that
    /// put the first one off (Lost Lace's, in her cross slash) dies on a later one. A death heard is not asked for again:
    /// that would play its start, and pay, twice.
    /// </summary>
    public static bool Dies(int before, int after, bool waits) =>
        after <= 0 && (before > 0 || after < before && waits);

    private static bool Answer(List<double> waiting, double at) {
        var i = waiting.FindIndex(t => System.Math.Abs(t - at) <= Window);
        if (i < 0) return false;
        waiting.RemoveAt(i);
        return true;
    }
}
