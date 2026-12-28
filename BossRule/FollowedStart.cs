using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace BossRule;

/// <summary>
/// (coop, 0.6 test PC, the project's ruling on opt-205's watch_leaves) A fight's start that went in another
/// player's game first is told to the scene host, whose own start then runs (StartGate.FollowOtherStart). That start
/// counted the fighters from the scene host's own view, where the starter's hero may not be in the arena yet (its
/// position not arrived): the starter was left out, and its partner, downed, died the plain way instead of watching
/// (Ant_19's Beastfly: "1 fighting" in both games). The game that started the fight is a fighter: the server names it
/// in the follow it relays, and the scene host's start adds it to the fighters and to the boss's scaling. Unity-free.
/// </summary>
internal static class FollowedStart {
    /// <summary>The follow state a game sends the scene host when the fight's start went there first.</summary>
    public const string Prefix = "Started in another game";

    private const char Sep = '|';

    /// <summary>Whether a followed start counts the game that started it (false: only those the scene host sees in).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // watch_leaves+starter's twin switches it off with a patch
    internal static bool CountsStarter() => true;

    /// <summary>The state the server relays: a followed start names the player whose game sent it.</summary>
    internal static string Stamp(string state, ushort sender) =>
        state == Prefix && CountsStarter() ? $"{Prefix}{Sep}{sender}" : state;

    /// <summary>Whether a relayed state is a followed start, and the player whose game started it (null: not named).</summary>
    internal static bool TryRead(string state, out ushort? starter) {
        starter = null;
        if (state == Prefix) return true;
        if (!state.StartsWith(Prefix + Sep, StringComparison.Ordinal)) return false;
        if (ushort.TryParse(state.Substring(Prefix.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var id)) {
            starter = id;
        }

        return true;
    }

    /// <summary>
    /// (0.7.1 looks) The FSM event the hold still keeps when this game's start follows another's, sent on once the fight
    /// is on: the starter's hero can still read as outside here, so the hold kept the event, and the gate's disarming
    /// dropped it: this game's player stood there with no talk, and the boss never came. Null when the start got through.
    /// </summary>
    internal static string? StillHeld(string? pending) => KeepsHeld() ? pending : null;

    /// <summary>Whether a held start event outlives the disarming (false: dropped, as before 0.7.1).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // start_elsewhere+held's twin switches it off with a patch
    internal static bool KeepsHeld() => true;

    /// <summary>
    /// (0.7.3) Whether a followed start leaves out this clip of the local hero: the pose of picking something up belongs
    /// to the player who did. The kelp crew's fight starts at a pickup, and the other player's hero struck the pose too.
    /// </summary>
    internal static bool LeavesOut(string? clip) => clip?.StartsWith("Collect", StringComparison.Ordinal) == true && KeepsPose();

    /// <summary>Whether the pose stays the starter's own (false: both heroes strike it, as before).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)] // probe_kelp+pose's twin switches it off with a patch
    internal static bool KeepsPose() => true;

    /// <summary>The other players a start reports as fighting: those this game sees in the arena, and the starter.</summary>
    internal static ushort[] Others(IEnumerable<ushort> seenIn, ushort? starter) {
        var others = seenIn.ToList();
        if (starter is { } id && CountsStarter() && !others.Contains(id)) others.Add(id);
        return others.ToArray();
    }
}
