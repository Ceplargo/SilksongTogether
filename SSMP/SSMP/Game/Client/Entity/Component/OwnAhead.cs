using System;
using System.Linq;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 looks) A followed stage copy whose own FSM got ahead of the scene host's update in hand keeps its own
/// place, parts and damage until the host's word reaches it. The Skull King's boulders (Bone_Boulder SK, FSM Control):
/// the copy lands and breaks itself (Drop, LAND, Break: its sprite off, break_effects and Impact Damager on), and the
/// follow, with the host's update still in Drop, set its parts back (FollowsParts: the boulder shown again, its impact
/// off) and put it where the host's still fell; the host's Break, a one-way delay later, broke it a second time on the
/// friend's screen (137 of 168 falls, 2026-12-10). The copy's FSM entered Break once. Held at most MaxHoldS: past it the
/// follow takes over again (ThrownComponent prints a line). Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class OwnAhead {
    /// <summary>Object name start, FSM, the state its own FSM is in, the host's state it is ahead of.</summary>
    private static readonly (string Prefix, string Fsm, string Own, string Host)[] Rows = [
        ("Bone_Boulder SK", "Control", "Break", "Drop"),
        // (0.7 sounds A) the Fourth Chorus's lava rocks: the copy's own Blow at the lava, then put back where the host's
        // still fell, blew and splashed a second time (sb-cut's 2026-12-11_235246-sweep, friend first at lag 50)
        ("SG Lava Rock", "Control", "Blow", "Drop")
    ];

    /// <summary>The longest the copy keeps its own state ahead of the host's word.</summary>
    public const float MaxHoldS = 0.5f;

    /// <summary>Whether a row lists the copy's own state as ahead of the host's state in hand.</summary>
    public static bool Listed(string name, string fsm, string own, string host) {
        foreach (var row in Rows) {
            if (own == row.Own && host == row.Host && fsm == row.Fsm && name.StartsWith(row.Prefix, StringComparison.Ordinal)) {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// (coop, 0.7.1 looks) Whether that part of a thrown copy is its burst: a wisp fireball's (the Father of the Flame's,
    /// a Farmer Wisp's, his flame wave's small ones, which have no FSM). It bursts by its own touch in every game, and the
    /// part then stays on until it goes back to its pool. The host's word in hand was often still from the flight, so the
    /// follow switched the burst off and flew the copy on for 0.02 to 0.1 s, and it burst again (NOTES 3210).
    /// (0.7.3) The kelp pirates' Hulk's bombs too: 6 burst sounds for 3 bombs on the friend's screen (NOTES 3794). And the
    /// Seafarer captain's cannonballs: the word in hand put a burst's hurt box, on for 0.05 s, off before it showed (2 of 10,
    /// NOTES 3741).
    /// </summary>
    public static bool IsBlast(string name, string part) =>
        part.StartsWith("Explosion", StringComparison.Ordinal) && (name.StartsWith("Wisp Fireball", StringComparison.Ordinal) ||
                                                                   name.StartsWith("Bay Kelp Jelly Bomb", StringComparison.Ordinal) ||
                                                                   name.StartsWith(CaptainsBall, StringComparison.Ordinal) ||
                                                                   CannonballBursts.IsBall(name) && CannonballBursts.Shares());

    public const string CaptainsBall = "Bay Pirate Boss Cannonball";

    /// <summary>Whether a copy's own burst is ahead of the host's word (the part on here, off there).</summary>
    public static bool Blew(bool own, bool host) => own && !host;

    /// <summary>Whether a listed copy still keeps its own state, sinceOwn s after its own FSM got ahead.</summary>
    public static bool Keeps(float sinceOwn) => sinceOwn >= 0f && sinceOwn <= MaxHoldS && Holds();

    /// <summary>The switch the twin skips: the follow sets its parts and place as the host's update has them, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Holds() => true;

    /// <summary>
    /// (coop, 0.7 hits) Object name start, FSM and the host's state in which a stage copy is placed at the update's place
    /// with no prediction: the Skull King's boulder broken on his body in the scene host's game (Break at y 9.66), whose
    /// copy the follow placed on down on the update's fall (-32.35 units a second), its Impact Damager on 1.7 units low,
    /// inside him, until the next update (220751-sweep-pair4, lag 50).
    /// </summary>
    private static readonly (string Prefix, string Fsm, string Host)[] Rests = [
        ("Bone_Boulder SK", "Control", "Break")
    ];

    /// <summary>Whether the host's state in a copy's update is one it rests in, placed where the host's is.</summary>
    public static bool AtRest(string name, string fsm, string host) {
        foreach (var row in Rests) {
            if (host == row.Host && fsm == row.Fsm && name.StartsWith(row.Prefix, StringComparison.Ordinal)) {
                return PlacesAtRest();
            }
        }

        return false;
    }

    /// <summary>The switch the twin skips: the follow predicts on from the update's speed, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool PlacesAtRest() => true;

    /// <summary>
    /// (coop, 0.7 hits) Object name starts whose predicted copy stops at the first solid collider between the host's last
    /// place and the predicted one: the Skull King's boulder, which lands on his body in the scene host's game, was
    /// predicted on through the copy of him (drawn up to 1.7 units into him) and, with the host's word late, broke on
    /// the floor below him (Bonetown at lag 50 with its updates held 0.1 s, 224626-sweep-pair4: y 6.42 for 9.06).
    /// </summary>
    private static readonly string[] Solids = ["Bone_Boulder SK"];

    /// <summary>Whether a predicted copy of this name stops at the first solid collider in its way.</summary>
    public static bool StopsAtSolids(string name) =>
        Solids.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)) && StopsBeforeSolids();

    /// <summary>The switch the twin skips: the copy is predicted on through solids, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StopsBeforeSolids() => true;

    /// <summary>
    /// (coop, 0.7 hits) Whether a stopping copy stops on a collider: one solid in its own collision layers, or one tagged
    /// Boss, which the game's own boulder breaks on (its Drop state's Trigger2dEventLayer, collideTag Boss) and its copy
    /// does not (CopyPassesStage): the Skull King's copy is on layer 11, outside its Terrain Detector's layers, so the
    /// copy fell through him and broke on the floor (Bonetown at lag 50, 2026-12-12_011028-sweep-pair4: y 6.51 for 9.06).
    /// </summary>
    public static bool StopsOn(bool inOwnLayers, string tag) => inOwnLayers || (tag == "Boss" && StopsOnBoss());

    /// <summary>The switch the twin skips: the copy stops only on its own layers' solids, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StopsOnBoss() => true;

    /// <summary>
    /// (coop, 0.7 hits) Whether a stopping copy whose way, cast one frame past its placed spot, meets a solid
    /// <paramref name="nearest"/> along it waits at the placed spot, its speed none: the solid is past the
    /// <paramref name="placed"/> move, in the part its speed would carry it on in the frame. One nearer is placed on it.
    /// The boulder kept its fall speed and the physics step after the placing carried it 1.14 units into the floor
    /// before its own LAND (Bone_15 at lag 50, 2026-12-12_020944-sweep-pair4: y 12.37 for 13.51).
    /// </summary>
    public static bool WaitsAhead(float nearest, float placed) => nearest > placed;
}
