using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7 sounds A; the project's order on SBE1 and SBE2) A followed copy placed past the scene host's
/// landing enters the bounce its own FSM never reached. The Bell Beast's AtkBells (Control) land in In Air's own position
/// check (LAND below Ground Y to Bounce: bell_impact_new_bell, the bell on the ground and its speed up 14, FINISHED to In
/// Air), so no update names the Bounce. With the friend's game stalled at a bell's peak, no lag (the mini PC's SBE1,
/// host first, Charge Antic: its log 1.435 to 1.536 s; SBE2, friend first, Rage Antic), the copy hung at 4.31 through the
/// host's landing and was then placed at the host's rising place, 3.30, above the ground: its own FSM never landed, and
/// the last ring of the attack was missing in that game. The update after the host's landing still shows In Air, but
/// rising faster than the copy: a bell under gravity speeds up only by a bounce. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class PlacedLandings {
    /// <summary>Object name prefix, FSM, the flying state, the landing state.</summary>
    private static readonly (string Prefix, string Fsm, string Air, string Landing)[] Rows = [
        ("BoneBeast AtkBell", "Control", "In Air", "Bounce")
    ];

    /// <summary>How much faster up the host's update must rise than the copy moves: a frame's gravity and an update's
    /// prediction are well under it; a bounce sends the bell up at 14.</summary>
    public const float MinRise = 5f;

    /// <summary>
    /// The landing state the copy enters before it is placed, or null: both its FSM and the host's update in the flying
    /// state, the host's bell rising at least <see cref="MinRise"/> faster than the copy, the copy did not bounce itself
    /// within OwnBounce.MaxHold (its own landing, or a given Bounce, rang it already), and since the copy's last bounce the
    /// host's updates showed its bell rise and then fall (<paramref name="hostFell"/>), so this rise is a landing after
    /// the copy's own. Without that, an update late enough showed the rise from the landing the copy had rung itself: at
    /// lag 50 with the friend's updates 0.2 s late, about one bounce in three rang twice (2026-12-12_135629).
    /// </summary>
    public static string? Lands(string name, string fsm, string copyState, string hostState, float copyVy, float hostVy,
        float sinceOwnBounce, bool hostFell) {
        if (sinceOwnBounce >= 0f && sinceOwnBounce <= OwnBounce.MaxHold || !hostFell || hostVy - copyVy < MinRise ||
            !Enters()) {
            return null;
        }

        foreach (var row in Rows) {
            if (name.StartsWith(row.Prefix, StringComparison.Ordinal) && fsm == row.Fsm && copyState == row.Air &&
                hostState == row.Air && hostVy > 0f) {
                return row.Landing;
            }
        }

        return null;
    }

    /// <summary>The switch the twin skips: the copy is placed past the host's landing with no ring, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Enters() => true;
}
