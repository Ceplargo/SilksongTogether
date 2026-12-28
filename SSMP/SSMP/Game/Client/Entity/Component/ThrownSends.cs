using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.4 enemies Task 3 Step 5) Which of the scene host's thrown objects an update carries: one fallen far below
/// its room, or flown far past either side, can no longer matter (a Widow's bell once fell on to y -1188902, still
/// active), and an update counts its objects in a byte.
/// </summary>
internal static class ThrownSends {
    /// <summary>The most objects one update carries: its count is a byte.</summary>
    public const int MaxSent = byte.MaxValue;

    /// <summary>Units past the room's bottom or sides (its tilemap, from 0) an object may be and still matter: the
    /// camera never shows more than about 9 past them.</summary>
    public const float Margin = 20f;

    /// <summary>(0.7 hits) Units below the room an object that runs on (<see cref="RunsOn"/>) is still sent: the Widow's
    /// bells end themselves by y -72 (NOTES), and one once fell to y -1188902.</summary>
    public const float Deepest = 100f;

    /// <summary>Whether far-out objects are left out. Off: every object still active is sent.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Prunes() => true;

    /// <summary>
    /// Whether an object at (x, y) can still matter in a room this wide: not far below it nor far past either side
    /// (above it, it may still fall back in).
    /// </summary>
    public static bool Matters(float x, float y, float width) {
        return y >= -Margin && x >= -Margin && x <= width + Margin;
    }

    /// <summary>
    /// (0.7 sounds B) Objects the scene host still sends past the prune line (<see cref="Matters"/>), so the other games
    /// do not end their copies there: each ends itself soon, and still plays a sound out there. The Last Judge's Flame
    /// Wave spawns at x 79.6 in Coral_Judge_Arena (sceneWidth 62, the line at 82) and drifts past the line before its
    /// ring (its Flare's one-shot, 0.75 s in); the friend's copy ended at the line, so its ring never played (NOTES 1570).
    /// It recycles itself 3 s into Flare.
    /// (0.7 looks) Or its particles still lie in the room: the Last Judge's Stomp Wave crosses the line about 0.5 s after
    /// its stomp, and the steam it left along the floor went with the friend's copy there, 1.8 s before the host's
    /// (NOTES 2780). It ends itself about 2.5 s after the stomp.
    /// (0.7 hits) The Widow's bells fall through the floor and recycle themselves 1 s after they land; the friend's copy
    /// ended at the line about 0.5 s in, and the rock dust it left on the floor went with it (NOTES 2687).
    /// (0.7.3) A dead pirate's loose cannon or ball (<see cref="FollowedCorpses.IsPiece"/>) that falls into the sea blows up
    /// about 3 s after the death, up to 9 units past the line, with its boom and shake.
    /// (0.7.3) A pirate Cannon's shot ball (<see cref="CannonballBursts.IsBall"/>) that falls out of Bay_Fort_03 bursts within
    /// 2 s of its last touch, as deep as y -75.5; the friend's copy went at the line without its burst (NOTES 3689). It
    /// recycles itself after the burst.
    /// </summary>
    private static readonly string[] RunsOnNames = ["Last Judge Flame Wave", "Last Judge Stomp Wave", "Spinner AtkBell"];

    /// <summary>Whether an object of this name is still sent past the prune line, down to
    /// <see cref="Deepest"/>.</summary>
    public static bool RunsOn(string name, float y) =>
        KeepsRunners() && y >= -Deepest &&
        (System.Array.Exists(RunsOnNames, name.StartsWith) || FollowedCorpses.IsPiece(name) ||
         CannonballBursts.IsBall(name));

    /// <summary>The Flame Wave's twin switches it off with a patch: every object ends at the line again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsRunners() => true;

    /// <summary>
    /// (0.7 sounds B) One-frame states that go out at once, even within ThrownComponent's MinInterval of the last send:
    /// (object name prefix, FSM, state). A Widow's bell slung up from the floor can sit under its Air's ground line
    /// (Ground Y 7.5 - 0.1) in its first frame: the scene host's game takes it to End Pause, which rings
    /// (bell_goomba_emerge_from_under, bell_impact_new_bell), and back to Air the next frame. That came about 10 ms after
    /// the spawn's own send, inside MinInterval, so no update said End Pause and the other games' copies never rang it:
    /// 26 of the 26 bell_goomba_emerge_from_under and 29 of the 40 bell_impact_new_bell the friend's game missed in her
    /// rows played 0.01 s after a bell's spawn (its check: widow_spawn_ring; NOTES 1573).
    /// </summary>
    private static readonly (string Prefix, string Fsm, string State)[] AtOnceStates = [
        ("Spinner AtkBell", "Control", "End Pause")
    ];

    /// <summary>Whether a followed object's FSM entering this state goes out at once.</summary>
    public static bool AtOnce(string name, string fsm, string state) =>
        SendsPasses() && System.Array.Exists(AtOnceStates, r => name.StartsWith(r.Prefix) && fsm == r.Fsm && state == r.State);

    /// <summary>The twin switches it off with a patch: such a state waits for MinInterval again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SendsPasses() => true;

    /// <summary>(coop, 0.4 enemies) The most pruned numbers one update names (each a byte).</summary>
    public const int MaxPruned = 32;

    /// <summary>(coop, 0.4 enemies) How many updates name each pruned number: a lost one's resend is dropped once a
    /// newer update goes (ResendRules.DropsOldThrows), so the next ones say it again.</summary>
    public const int PrunedSends = 5;

    /// <summary>(coop, 0.4 enemies) Whether an update names the objects the scene host pruned, so the other games end
    /// their copies: left out of an update, a copy finishes by itself, and a Widow's bell copy whose bell the host
    /// pruned rose on for good, its hurt box on, through the next rooms (plan2, 2026-11-17, t3s5-merged-plan2-p1-0910).
    /// Off: pruned objects are only left out.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SaysPruned() => true;

    /// <summary>
    /// (coop, 0.4 enemies) The pruned numbers the next update names: up to <see cref="MaxPruned"/> of
    /// <paramref name="pending"/> (each number's sends left) into <paramref name="said"/>, a send counted off each; one
    /// named <see cref="PrunedSends"/> times leaves <paramref name="pending"/>.
    /// </summary>
    public static void Say(Dictionary<byte, int> pending, List<byte> said) {
        said.Clear();
        foreach (var number in pending.Keys) {
            if (said.Count >= MaxPruned) break;
            said.Add(number);
        }

        foreach (var number in said) {
            if (--pending[number] <= 0) pending.Remove(number);
        }
    }
}
