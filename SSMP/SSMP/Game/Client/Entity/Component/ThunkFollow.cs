using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) Other games: a followed copy of Moorwing's sickle thunks when the scene host's does, not at its
/// own terrain touch. Her sickle's Control enters Thunk (straight_pin_wall_hit, its Damager and Clasher off) from a Shot
/// state when its own CheckCollisionSide finds terrain beside, above or (a Curve shot) under it. The copy is placed on
/// the host's path each frame and moved by its own speed in between, so its own touch came at its own moment: 49 of
/// 3393 pin rings over 154 Moorwing rows had none in the other game within 0.3 s, mostly one game's sickle thunking as
/// it touched the floor and the other's at the end of its slide, 0.5 to 2 s apart (2026-12-08_114122-sweep-pair3), and
/// five copies rang under 0.15 s after the shot, spawned against terrain at the boss copy's place (NOTES 1583). A
/// listed copy's touch checks now find nothing; Give sets the scene host's Thunk. Unity-free, so SSMP.Tests tests it.
/// (coop, 0.7.1 sounds B) The Ant Queen's Carmelita Sickle too (thrown in her room alone; Collision2dEventLayer's COLLIDE
/// to Thunk): after a stall in the host's game its copy touched a wall, was placed on the host's path again with its
/// collider back on, and touched once more: a second hunter_child_sickle_wall_hit (NOTES 2897, 3195).
/// (coop, 0.7.2) The Roachkeeper Chef's blobs too (Fall's CheckCollisionSide, LAND to Land): a copy burst on the floor's
/// edge, its hurt box off, where the host's fell on past it (NOTES 3452).
/// </summary>
internal static class ThunkFollow {
    /// <summary>Object name prefix and FSM whose touch checks send only the events that lead to Thunk (TERRAIN L, R and
    /// U, through Terrain L, R and U; a Curve shot's TERRAIN D, from its bottom hit; a blob's LAND, to Land).</summary>
    private static readonly (string Prefix, string Fsm)[] Rows =
        [("Vampire Gnat Sickle", "Control"), ("Carmelita Sickle", "Control"), ("Chef Maggot Blob", "Control")];

    /// <summary>Whether a followed copy's own touch check is left out: not once it is released (past the
    /// prediction and ThrownPrediction.MaxWait with no update it flies by itself, and its own touch ends its flight,
    /// its hurt box off, as in the game alone).</summary>
    public static bool SkipsTouch(string name, string fsm, bool released) => Skips(Lists(name, fsm), released);

    /// <summary>Whether an object's FSM is listed: read once per copy (ThrownComponent's Copy.ThunkFsm), as an
    /// object's name is a new string on each read.</summary>
    public static bool Lists(string name, string fsm) =>
        Array.Exists(Rows, r => name.StartsWith(r.Prefix, StringComparison.Ordinal) && fsm == r.Fsm);

    /// <summary>SkipsTouch for an FSM whose listing was read before.</summary>
    public static bool Skips(bool listed, bool released) => listed && !released && Follows();

    /// <summary>(0.7.1 sounds B) Whether a copy given this state sticks at a contact point its own touch would have
    /// stored: her Thunk puts the sickle's picture at Contact Point, turned by Contact Normal, and breaks it at once when
    /// it has no terrain there (its RayCast2dV2).</summary>
    public static bool Sticks(string name, string fsm, string state) => state == "Thunk" && fsm == "Control" &&
        name.StartsWith("Carmelita Sickle", StringComparison.Ordinal) && Follows();

    /// <summary>(0.7.4) Whether a copy given this state is put where the scene host's is first: the state stops it (no body
    /// any more) and breaks it at once when its ray finds no terrain. Told a lag late, a pin still stood short of the wall
    /// the host's had stuck in.</summary>
    public static bool LooksForWall(bool rayBreaksIt, bool stands) => rayBreaksIt && stands && Follows();

    /// <summary>The switch the twin skips (a skipped bool method returns false): each copy thunks at its own touch again.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Follows() => true;
}
