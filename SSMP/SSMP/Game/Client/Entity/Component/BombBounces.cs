using System;
using System.Runtime.CompilerServices;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop, 0.7.1 looks; NOTES 2973, cause 4) A followed bomb of Trobbio's rings its bounce when the scene host's does. Its
/// FSM plays trobbios_projectile_bounce in three one-frame states, so no update names them, and each copy rang at its own
/// touches: placed on the host's path, it met the ground again after the host's bomb had left it. The friend's game played
/// up to 16 bounces too many in one attack, or missed some (2026-12-20_014735 and 015501-sweep-pair2). Now the scene host
/// counts each bomb's bounces, the count rides the update already sent (a byte for each thrown object), and a copy rings
/// once for each it has not rung; its own touches are silent. A lost update costs nothing: the next one carries the
/// count. Unity-free, so SSMP.Tests tests it.
/// </summary>
internal static class BombBounces {
    private static readonly string[] Names = ["Trobbio Bomb", "Trobbio Cross Bomb"];

    /// <summary>The states that ring a bounce off the stage.</summary>
    private static readonly string[] States = ["Floor", "Wall L", "Wall R"];

    /// <summary>A bomb that thinks it stopped kicks itself left or right, and rings as it does. A copy, placed on the
    /// host's path, thought so in mid-air: all the bounces it still rang by itself (11 of 11, 2026-12-20_034841-sweep-pair2).
    /// A nail's strike comes to the same states from Air: that is the striking player's, and stays each game's own.</summary>
    private const string Kicks = "Stopped Fix";

    /// <summary>The state whose sound a copy plays: the three have one clip, pitch range and volume.</summary>
    public const string Rings = "Floor";

    /// <summary>More than this at once is not a run of bounces but an older update, come late (a byte wraps).</summary>
    public const int Most = 8;

    /// <summary>Whether a state's sound is a followed bomb's bounce. The state first: every one-shot action asks.</summary>
    public static bool Lists(string state, string? before, string fsm, string name) =>
        (Array.IndexOf(States, state) >= 0 || before == Kicks) && fsm == "Control" &&
        Array.Exists(Names, n => name.StartsWith(n, StringComparison.Ordinal));

    /// <summary>(coop, 0.7.1 sounds B, NOTES 3199) Whether a copy takes the scene host's size with each update: the Bell
    /// Eater's bomb is squashed to 1.25 by 0.75 for 0.1 s at a bounce, and its copy often stayed so all its flight, so its
    /// blast, a circle on it, hurt 9.2 units across, not 7.3 (29 of about 90 blasts, both orders).</summary>
    public static bool TakesSize(string name) =>
        name.StartsWith("Giant Centipede Bomb", StringComparison.Ordinal) && SharesSize();

    /// <summary>The switch the twin skips: the copy keeps the size its own FSM left it, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool SharesSize() => true;

    /// <summary>How many bounces a copy still has to ring: the host's count past the one it rang to.</summary>
    public static int Due(byte rung, byte host) {
        var due = (byte) (host - rung);
        return due <= Most ? due : 0;
    }

    /// <summary>
    /// The count a late copy (ThrownComponent.CopiesLate) has rung to. Out before this game came into the room: all of the
    /// host's, they were before its time. Else the message of its throw was lost here, and it owes every one: three bombs
    /// thrown with one lost message were silent as they left his hands (2026-12-20_103004-sweep-pair2, lag 50).
    /// </summary>
    public static byte RungAtStart(bool cameIn, byte host) => cameIn || host > Most || !RingsMissed() ? host : (byte) 0;

    /// <summary>The switch bomb_arming+missed's twin skips: a late copy owes none, as before.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool RingsMissed() => true;

    /// <summary>The switch a twin skips (a skipped bool method returns false): each copy rings its own touches again, and
    /// none of the host's.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Shares() => true;

    /// <summary>The switch bomb_arming+ring's twin skips. A used bomb rings once as it is thrown, before it is followed, a
    /// new one does not, and each game has its own pool: 3 of about 150 throws rang one fewer in the friend's game
    /// (2026-12-20_061354-sweep-pair2). So the host's count starts with that ring and the copy's own is silent.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool CountsThrow() => true;
}
