using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds B) A followed copy that bounced itself is not given the scene host's bounce state again. The Bell
/// Beast's AtkBells (FSM Control) bounce in their own FSM in every game (First Bounce: bell_ball_bounce; Bounce:
/// bell_impact_new_bell), and OwnBounce keeps the copy's own motion. The host's next update, about 60 ms later, still
/// said Bounce, and Give set it again: a second impact with no FSM running it (the sight log's "by" none). Since
/// OwnBounce those were the friend's only extras: 5, 6, 15, 8, 6, 6 and 6 in seven runs, its own impacts as many as the
/// host's. A bounce the copy did not make itself still takes the host's state. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class OwnStates {
    /// <summary>Object name prefix, FSM, the bounce states its own FSM enters.</summary>
    private static readonly (string Prefix, string Fsm, string[] States)[] Rows = [
        ("BoneBeast AtkBell", "Control", ["Bounce", "First Bounce"]),
        // (0.7 sounds B) the Widow's bells: Air's own position checks turn it at a wall (Wall L, Wall R:
        // bell_ball_bounce), on the ground (Bounce) or under it (End Pause: bell_goomba_emerge_from_under and
        // bell_impact_new_bell)
        ("Spinner AtkBell", "Control", ["Wall L", "Wall R", "Bounce", "End Pause"])
    ];

    /// <summary>Whether the copy keeps its own state: given one of its bounce states within OwnBounce.MaxHold of its
    /// own bounce.</summary>
    public static bool Skips(string name, string fsm, string to, float sinceOwnBounce) {
        if (sinceOwnBounce < 0f || sinceOwnBounce > OwnBounce.MaxHold) {
            return false;
        }

        foreach (var row in Rows) {
            if (name.StartsWith(row.Prefix, StringComparison.Ordinal) && fsm == row.Fsm &&
                Array.IndexOf(row.States, to) >= 0 && Keeps()) {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the copy's own entry to state is one a row lists (ThrownComponent notes the entries Give did not
    /// make).</summary>
    public static bool Lists(string name, string fsm, string state) {
        foreach (var row in Rows) {
            if (name.StartsWith(row.Prefix, StringComparison.Ordinal) && fsm == row.Fsm &&
                Array.IndexOf(row.States, state) >= 0) {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a flung copy keeps its own motion: its own FSM entered own (a listed state) within
    /// OwnBounce.MaxHold, and the host's update in hand shows neither that state nor the same turn (a wall: its x speed
    /// the copy's way; a bounce: rising). Placed from an update from before the host's own turn, the Widow's bell
    /// crossed the wall or ground line again and its own position checks rang it again. (0.7.2, NOTES 3228) End Pause not
    /// while the copy is still <paramref name="underLine"/> and the host's bell rises: kept there, its own Air rang it
    /// again (two bells of 249, 2026-12-22_080959-pair2).</summary>
    public static bool Holds(string own, float sinceOwn, string hostState, float hostVx, float hostVy, float ownVx, bool underLine = false) {
        if (sinceOwn < 0f || sinceOwn > OwnBounce.MaxHold || hostState == own || !Keeps()) {
            return false;
        }

        if (own.StartsWith("Wall", StringComparison.Ordinal)) {
            // (0.7 sounds B) while the host's bell still flies toward that wall: a copy whose own turn reversed an x
            // speed of 0 (a physics stop) stayed at the line after the host's turn, sank under Ground Y and landed
            // (2026-12-11_213242-sweep Chase Antic; read D's Slams R 2)
            if (!ReadsHostTurn()) return System.Math.Sign(hostVx) != System.Math.Sign(ownVx);
            return own == "Wall L" ? hostVx < 0f : hostVx > 0f;
        }

        return own == "Bounce" || underLine ? hostVy < 0f : true;
    }

    /// <summary>The least jump against its speed read as its own wall turn: Wall L and Wall R set it on the wall line,
    /// 0.1 past it; a frame's own motion is along its speed.</summary>
    public const float MinJump = 0.05f;

    /// <summary>Whether the copy's x moved back against the x speed the follow gave it since its last late update (its own
    /// FSM put it on the wall line).</summary>
    public static bool JumpedBack(float jump, float setX) => setX != 0f && jump * setX < 0f && System.Math.Abs(jump) >= MinJump;

    /// <summary>(0.7 sounds B; 2026-12-12_133951-pair2) Whether a wall turn read from the copy's speed or a jump back is
    /// one: within WallTurns.Near of that wall's line (its own Wall L X / Wall R X), where Wall L and Wall R set it. Mid-room
    /// the copy's x went back 0.36 against the follow's speed as the host's bell fell through the floor; read as Wall L,
    /// Holds kept it still 0.24 s while the host's bell flew on left, up to 6.7 units off. Without its lines (NaN), as
    /// before.</summary>
    public static bool AtLine(string turn, float x, float leftX, float rightX) {
        if (!ReadsAtLine() || float.IsNaN(leftX) || float.IsNaN(rightX)) return true;
        return turn == "Wall L" ? System.Math.Abs(x - leftX) <= WallTurns.Near
            : turn != "Wall R" || System.Math.Abs(x - rightX) <= WallTurns.Near;
    }

    /// <summary>The switch the mid-room twin skips: a wall turn is read anywhere, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ReadsAtLine() => true;

    /// <summary>(0.7 sounds B) The switch the wall pin's twin skips: a wall turn holds while the two x speeds' signs
    /// differ, as before (a copy still at the line holds after the host's turn).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool ReadsHostTurn() => true;

    /// <summary>The switch a twin skips: the host's bounce state is set again, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Keeps() => true;
}
