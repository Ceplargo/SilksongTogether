using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B; the project, NOTES 1761) A followed copy makes the wall turn the scene host's update shows,
/// once, when its own FSM missed it. The Widow's bells turn at a wall in Air's own position checks (x past Wall L X or
/// Wall R X: WALL L or WALL R), in a one-frame state (Wall L, Wall R: bell_ball_bounce, the wall's slam effect, FINISHED
/// to Air), so no update names it; the copy rang it only if its own place crossed that line. Placed from updates, with
/// the bell falling fast along the wall, it sometimes did not (lag 50, friend first: one turn missed in 2 of 3 runs). The
/// update after the host's turn still shows it: the x speed flipped, near the wall line. The host decides the turn; the
/// copy only plays it. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class WallTurns {
    /// <summary>Object name prefix, FSM, the flying state, the wall states, their lines' and the ground's variables.</summary>
    private static readonly (string Prefix, string Fsm, string Air, string Left, string Right, string LeftX, string RightX,
        string GroundY, string Landed)[] Rows = [
        ("Spinner AtkBell", "Control", "Air", "Wall L", "Wall R", "Wall L X", "Wall R X", "Ground Y", "End Pause")
    ];

    /// <summary>How far inside a wall line the update after the turn may show the bell: Wall L and Wall R set it 0.1 inside
    /// and an update goes out at most 1/15 s later, at the bell's top x speed of about 11.3 units/s, 0.85 units.</summary>
    public const float Near = 1.5f;

    /// <summary>The row for this object and FSM, or -1.</summary>
    public static int Row(string name, string fsm) {
        for (var i = 0; i < Rows.Length; i++) {
            if (name.StartsWith(Rows[i].Prefix, StringComparison.Ordinal) && fsm == Rows[i].Fsm) return i;
        }

        return -1;
    }

    /// <summary>Its variables: the wall lines' and the ground's.</summary>
    public static (string LeftX, string RightX, string GroundY) Lines(int row) =>
        (Rows[row].LeftX, Rows[row].RightX, Rows[row].GroundY);

    /// <summary>
    /// The wall state the copy enters, or null: the host's update shows its bell turned at a wall since the last one (its
    /// x speed flipped, now within <see cref="Near"/> inside that wall's line), still flying (the host's state the flying
    /// one, above the ground), and the copy is flying above the ground too and did not turn there itself.
    /// </summary>
    public static string? Turn(int row, string copyState, string hostState, float lastVx, float vx, float x, float y,
        float copyY, float leftX, float rightX, float groundY, string? ownTurn, float sinceOwnTurn) {
        if (row < 0 || !Rings()) return null;
        var r = Rows[row];
        if (copyState != r.Air) return null;
        // (0.7 sounds B, NOTES 2724) or the host's bell turned in its last frame above the ground line: its update shows
        // it under that line, still in Air or already landed (End Pause), or the copy is under it; it turns all the same
        var low = hostState == r.Air ? y <= groundY || copyY <= groundY : hostState == r.Landed;
        if (hostState != r.Air && !low || low && !RingsLanded()) return null;
        var wall = WallOf(row, lastVx, vx, x, leftX, rightX);
        if (wall == null) return null;
        // once per turn: not when its own FSM made that wall's turn within OwnBounce.MaxHold
        return ownTurn == wall && sinceOwnTurn >= 0f && sinceOwnTurn <= OwnBounce.MaxHold ? null : wall;
    }

    /// <summary>The wall the host's bell turned at since its last update, or null: its x speed flipped, now within
    /// <see cref="Near"/> inside that wall's line.</summary>
    private static string? WallOf(int row, float lastVx, float vx, float x, float leftX, float rightX) =>
        lastVx < 0f && vx > 0f && x >= leftX && x - leftX <= Near ? Rows[row].Left
        : lastVx > 0f && vx < 0f && x <= rightX && rightX - x <= Near ? Rows[row].Right
        : null;

    /// <summary>
    /// (0.7 hits, NOTES 2685) The wall a copy turned at inside the state Give just set, or null: a shot's bell given Air
    /// through Bounce while it was past a wall line ran Bounce, Air, Wall R and Air in that one step, and rang. Read from the
    /// state its FSM was in last; that turn is its own, so <see cref="Turn"/> does not ring it again for the same update.
    /// </summary>
    public static string? Ran(int row, string? lastState) =>
        row >= 0 && (lastState == Rows[row].Left || lastState == Rows[row].Right) && ReadsRun() ? lastState : null;

    /// <summary>
    /// (0.7 hits, NOTES 2688) Whether a place Give puts this row's copy at (GivenStates: the scene host's, before it enters
    /// End Pause or leaves it) is noted as the follow's. Not noted, the step back to it beside a wall was read as the
    /// copy's own wall turn (OwnStates.JumpedBack): it kept its own motion and, its body stopped, fell through the floor
    /// while the host's bell rose.
    /// </summary>
    public static bool NotesPlace(int row) => row >= 0 && NotesPlaces();

    /// <summary>The switch widow_wall_turns+rise skips: the place goes unnoted, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool NotesPlaces() => true;

    /// <summary>The switch widow_wall_turns+land skips: a turn run inside a given state goes unread, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ReadsRun() => true;

    /// <summary>
    /// (0.7 sounds B, NOTES 2362) The wall whose rings a landed copy plays, or null: the host's update shows a fresh turn
    /// (as <see cref="Turn"/> reads it, the host's bell still flying above the ground), and the copy's own FSM landed it
    /// (End Pause) within OwnBounce.MaxHold, before the turn's update came (lag 50: the host's bell landed 5 to 7 frames
    /// after its turn). It plays the wall state's rings only: entering the state would fly it again.
    /// (0.7 sounds B, NOTES 2724) Or the host's update already shows its bell landed (End Pause, under the ground): it
    /// turned and landed in the next frame, so no update showed it flying after the turn (2026-12-11_125743-sweep). Then
    /// the copy rings it whether it landed by itself or was given that landing in this update while still flying (the
    /// corner leg, 2026-12-11_215618-pair2), unless its own FSM turned at that wall within OwnBounce.MaxHold.
    /// </summary>
    public static string? Rung(int row, string copyState, string hostState, float lastVx, float vx, float x, float y,
        float leftX, float rightX, float groundY, string? ownTurn, float sinceOwnTurn) {
        if (row < 0 || !Rings() || !RingsLanded()) return null;
        var r = Rows[row];
        if (copyState == r.Air) return null;
        var wall = WallOf(row, lastVx, vx, x, leftX, rightX);
        if (wall == null) return null;
        var recent = sinceOwnTurn >= 0f && sinceOwnTurn <= OwnBounce.MaxHold;
        if (hostState == r.Air && y > groundY) return ownTurn == r.Landed && recent ? wall : null;
        // (NOTES 2724) the host's bell under the ground line, in Air or landed: it turned in its last frame above it
        return (hostState == r.Air || hostState == r.Landed) && !(ownTurn == wall && recent) ? wall : null;
    }

    /// <summary>The switch leg's red skips: a landed copy rings no turn again, and no copy rings a turn the host's update
    /// shows only as its landing (NOTES 2724) (the twin's Rings skips both).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool RingsLanded() => true;

    /// <summary>The switch in widow_wall_turns' twin skips: the copy rings only its own crossings again.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Rings() => true;
}
